using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using DexManager.Models;
using DexManager.Services;
using DexManager.Utils;
using Xunit;

namespace DexManager.Tests
{
    // Drives the real receiver over loopback TCP with the Companion wire format.
    // No ADB process is started: the session fields are installed directly, as the
    // Windows integration fixture does.
    public class PhoneTransferDestinationTests : IDisposable
    {
        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
        private readonly string _root;

        public PhoneTransferDestinationTests()
        {
            _root = Path.Combine(Path.GetTempPath(), "dxm-receive-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        public void Dispose()
        {
            try { Directory.Delete(_root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void Transfer_SavesDirectlyIntoConfiguredFolder_WithoutPhoneSubfolder()
        {
            using (var phone = new FixtureReceiver(_root, "Galaxy S24 Ultra", "token-a"))
            using (var client = new FixtureClient(phone.Port, "token-a", 3))
            {
                client.SendDirectory(1, "Album/Empty");
                client.SendFile(1, "Album/photo.jpg", Bytes("photo"));
                client.SendFile(2, "note.txt", Bytes("note"));
                Assert.True(client.Finish());
            }

            Assert.Equal("photo", File.ReadAllText(Path.Combine(_root, "Album", "photo.jpg")));
            Assert.True(Directory.Exists(Path.Combine(_root, "Album", "Empty")));
            Assert.Equal("note", File.ReadAllText(Path.Combine(_root, "note.txt")));
            Assert.Equal(new[] { "Album" }, Directory.GetDirectories(_root).Select(Path.GetFileName).ToArray());
        }

        [Fact]
        public void Transfer_KeepsExistingFileAndSavesNumberedCopy()
        {
            File.WriteAllText(Path.Combine(_root, "keep.txt"), "old");
            using (var phone = new FixtureReceiver(_root, "Phone A", "token-a"))
            using (var client = new FixtureClient(phone.Port, "token-a", 1))
            {
                client.SendFile(1, "keep.txt", Bytes("new"));
                Assert.True(client.Finish());
            }

            Assert.Equal("old", File.ReadAllText(Path.Combine(_root, "keep.txt")));
            Assert.Equal("new", File.ReadAllText(Path.Combine(_root, "keep (1).txt")));
        }

        [Fact]
        public void ConcurrentPhones_ReserveSeparateNames_AndCancelReleasesReservation()
        {
            using (var phoneA = new FixtureReceiver(_root, "Phone A", "token-a"))
            using (var phoneB = new FixtureReceiver(_root, "Phone B", "token-b"))
            {
                // Phone A has chosen "same.txt" but has not finished writing it, so only
                // the shared reservation keeps phone B from choosing the same name.
                var slow = new FixtureClient(phoneA.Port, "token-a", 1);
                slow.BeginFile(1, "same.txt", Bytes("from A"));
                WaitFor(() => Directory.GetFiles(_root, "*.dxpartial-*").Length == 1);

                using (var fast = new FixtureClient(phoneB.Port, "token-b", 1))
                {
                    fast.SendFile(1, "same.txt", Bytes("from B"));
                    Assert.True(fast.Finish());
                }
                Assert.Equal("from B", File.ReadAllText(Path.Combine(_root, "same (1).txt")));
                Assert.False(File.Exists(Path.Combine(_root, "same.txt")));

                // Cancelling phone A must not affect B and must release "same.txt".
                // The setting changes mid-transfer; the failure must still name the
                // folder the batch started in. The Failed event is published after
                // the batch released its reservations, so it is the point to wait for.
                PhoneTransferProgress failure = null;
                phoneA.Receiver.ProgressChanged += (sender, e) =>
                {
                    if (e.Progress.BatchId == slow.BatchId && e.Progress.Stage == PhoneTransferStage.Failed)
                        Volatile.Write(ref failure, e.Progress);
                };
                phoneA.Settings.Paths.PhoneToPcReceiveFolder = Path.Combine(_root, "..", "elsewhere");
                slow.Dispose();
                WaitFor(() => Volatile.Read(ref failure) != null);
                Assert.Equal(Path.GetFullPath(_root), failure.DestinationFolder);
                Assert.Empty(Directory.GetFiles(_root, "*.dxpartial-*"));
                using (var next = new FixtureClient(phoneB.Port, "token-b", 1))
                {
                    next.SendFile(1, "same.txt", Bytes("after cancel"));
                    Assert.True(next.Finish());
                }
                Assert.Equal("after cancel", File.ReadAllText(Path.Combine(_root, "same.txt")));
                Assert.Equal("from B", File.ReadAllText(Path.Combine(_root, "same (1).txt")));
            }
            Assert.Empty(Directory.GetDirectories(_root));
        }

        [Fact]
        public void Reservation_TreatsNfcAndNfdNamesAsTheSameName()
        {
            var nfc = "\uD55C\uAE00.txt";
            var nfd = nfc.Normalize(NormalizationForm.FormD);
            Assert.NotEqual(nfc, nfd);
            var reserve = typeof(PhoneTransferReceiver).GetMethod("ReserveRootPath", BindingFlags.NonPublic | BindingFlags.Static);
            var release = typeof(PhoneTransferReceiver).GetMethod("ReleaseRootReservations", BindingFlags.NonPublic | BindingFlags.Static);
            var first = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var second = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var a = (string)reserve.Invoke(null, new object[] { _root, nfc, first });
                var b = (string)reserve.Invoke(null, new object[] { _root, nfd, second });
                Assert.Equal(nfc, Path.GetFileName(a).Normalize(NormalizationForm.FormC));
                Assert.NotEqual(
                    Path.GetFileName(a).Normalize(NormalizationForm.FormC),
                    Path.GetFileName(b).Normalize(NormalizationForm.FormC));

                // Releasing one batch never frees a name owned by another batch.
                release.Invoke(null, new object[] { second });
                var c = (string)reserve.Invoke(null, new object[] { _root, nfc, second });
                Assert.NotEqual(Path.GetFileName(a), Path.GetFileName(c));
            }
            finally
            {
                release.Invoke(null, new object[] { first });
                release.Invoke(null, new object[] { second });
            }
        }

        private static byte[] Bytes(string text) { return Encoding.UTF8.GetBytes(text); }

        private static void WaitFor(Func<bool> condition)
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (!condition())
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("Receiver did not reach the expected state.");
                Thread.Sleep(20);
            }
        }

        private sealed class FixtureReceiver : IDisposable
        {
            private readonly PhoneTransferReceiver _receiver;
            public int Port { get; private set; }
            public PhoneTransferReceiver Receiver { get { return _receiver; } }
            public AppSettings Settings { get; private set; }

            public FixtureReceiver(string folder, string serial, string token)
            {
                var log = new LogService();
                var runner = new ProcessRunner(log);
                runner.BlockNewProcessesForWindowsShutdown();
                var adb = new AdbService(Path.Combine(folder, "..", "unused-adb"), 1000, runner, log);
                var settings = AppSettings.CreateDefault();
                settings.Features.PhoneToPcTransferEnabled = true;
                settings.Paths.PhoneToPcReceiveFolder = folder;
                Settings = settings;
                _receiver = new PhoneTransferReceiver(adb, new SettingsService(log), settings, log, new DeviceRuntimeSessionRegistry());
                typeof(PhoneTransferReceiver).GetField("_serial", Hidden).SetValue(_receiver, serial);
                typeof(PhoneTransferReceiver).GetField("_token", Hidden).SetValue(_receiver, token);
                typeof(PhoneTransferReceiver).GetMethod("EnsureListener", Hidden).Invoke(_receiver, null);
                var listener = (TcpListener)typeof(PhoneTransferReceiver).GetField("_listener", Hidden).GetValue(_receiver);
                Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            }

            public void Dispose()
            {
                _receiver.RequestWindowsShutdown();
                _receiver.Dispose();
            }
        }

        private sealed class FixtureClient : IDisposable
        {
            private readonly TcpClient _client = new TcpClient();
            private readonly NetworkStream _stream;
            public Guid BatchId { get; private set; }

            public FixtureClient(int port, string token, int itemCount)
            {
                _client.Connect(IPAddress.Loopback, port);
                _stream = _client.GetStream();
                _stream.ReadTimeout = 10000;
                _stream.WriteTimeout = 10000;
                Int(PhoneTransferProtocol.Magic);
                Int(PhoneTransferProtocol.Version);
                Str(token);
                BatchId = Guid.NewGuid();
                Str(BatchId.ToString());
                Int(itemCount);
                Long(-1);
                Assert.True(ReadResponse(), "receiver accepts the batch");
            }

            public void SendDirectory(int rootId, string path)
            {
                Header(0, rootId, path, 0);
            }

            public void SendFile(int rootId, string path, byte[] content)
            {
                BeginFile(rootId, path, content);
                Int(0);
            }

            public void BeginFile(int rootId, string path, byte[] content)
            {
                Header(1, rootId, path, content.Length);
                Int(content.Length);
                _stream.Write(content, 0, content.Length);
                _stream.Flush();
            }

            public bool Finish()
            {
                _stream.Flush();
                return ReadResponse();
            }

            public void Dispose()
            {
                _client.Client.LingerState = new LingerOption(true, 0);
                _client.Dispose();
            }

            private void Header(int kind, int rootId, string path, long size)
            {
                _stream.WriteByte((byte)kind);
                Int(rootId);
                Str(path);
                Long(size);
                Long(0);
            }

            private bool ReadResponse()
            {
                var status = _stream.ReadByte();
                PhoneTransferProtocol.ReadString(_stream);
                return status == 1;
            }

            private void Int(int value)
            {
                _stream.Write(new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value }, 0, 4);
            }

            private void Long(long value)
            {
                Int((int)(value >> 32));
                Int((int)value);
            }

            private void Str(string value)
            {
                var bytes = Encoding.UTF8.GetBytes(value);
                Int(bytes.Length);
                _stream.Write(bytes, 0, bytes.Length);
            }
        }
    }
}
