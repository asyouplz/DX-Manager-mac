using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using DexManager.Models;

namespace DexManager.Services
{
    // Asks phones directly for their Wireless debugging port. The port changes
    // every time adbd restarts, and "adb mdns services" can stay empty even
    // while the phone is advertising (observed on a Galaxy with adb 37.0.1).
    // Queries leave from a normal port and ask for a unicast reply, so no
    // inbound multicast has to reach this PC. Results are only candidates:
    // callers verify the phone identity after connecting.
    internal static class WirelessMdnsQuery
    {
        private const string ServiceType = "_adb-tls-connect._tcp";
        private const string ServiceName = ServiceType + ".local";
        private const int MdnsPort = 5353;
        private const ushort PointerType = 12;
        private const ushort ServiceRecordType = 33;

        internal static IList<AdbMdnsServiceRecord> Query(
            IEnumerable<string> hosts, int timeoutMs)
        {
            var results = new List<AdbMdnsServiceRecord>();
            var targets = new List<IPAddress>();
            foreach (var host in hosts ?? Enumerable.Empty<string>())
            {
                IPAddress address;
                if (IPAddress.TryParse(host ?? string.Empty, out address) &&
                    address.AddressFamily == AddressFamily.InterNetwork &&
                    !targets.Contains(address))
                    targets.Add(address);
            }
            // The phone's address may have changed since it was saved.
            targets.Add(IPAddress.Parse("224.0.0.251"));

            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork,
                    SocketType.Dgram, ProtocolType.Udp))
                {
                    socket.Bind(new IPEndPoint(IPAddress.Any, 0));
                    var query = BuildQuery();
                    var started = Environment.TickCount;
                    var resent = false;
                    Send(socket, query, targets);
                    var buffer = new byte[9000];
                    int elapsed;
                    while ((elapsed = unchecked(Environment.TickCount - started)) <
                        timeoutMs)
                    {
                        // UDP over Wi-Fi may lose the first packet.
                        if (!resent && results.Count == 0 && elapsed >= timeoutMs / 2)
                        {
                            resent = true;
                            Send(socket, query, targets);
                        }
                        if (!socket.Poll(50000, SelectMode.SelectRead)) continue;
                        try
                        {
                            EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                            var length = socket.ReceiveFrom(buffer, ref sender);
                            var source = (IPEndPoint)sender;
                            if (source.Port != MdnsPort) continue;
                            foreach (var record in Parse(
                                buffer, length, source.Address.ToString()))
                            {
                                if (!results.Any(known =>
                                    known.Host == record.Host &&
                                    known.Port == record.Port))
                                    results.Add(record);
                            }
                            // Leave a short time for other phones to answer.
                            if (results.Count > 0)
                                timeoutMs = Math.Min(timeoutMs,
                                    unchecked(Environment.TickCount - started) + 300);
                        }
                        catch (SocketException)
                        {
                            // Windows reports an ICMP error of an earlier send here.
                        }
                    }
                }
            }
            catch (SocketException)
            {
                // No usable network; the caller keeps its other candidates.
            }
            return results;
        }

        private static void Send(Socket socket, byte[] query,
            IEnumerable<IPAddress> targets)
        {
            foreach (var target in targets)
            {
                try
                {
                    socket.SendTo(query, new IPEndPoint(target, MdnsPort));
                }
                catch (SocketException)
                {
                    // One unreachable address must not stop the others.
                }
            }
        }

        internal static byte[] BuildQuery()
        {
            var bytes = new List<byte> { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (var label in ServiceName.Split('.'))
            {
                bytes.Add((byte)label.Length);
                bytes.AddRange(Encoding.ASCII.GetBytes(label));
            }
            // PTR, class IN with the unicast-response bit.
            bytes.AddRange(new byte[] { 0, 0, (byte)PointerType, 0x80, 1 });
            return bytes.ToArray();
        }

        // The packet comes from the network, so every offset is checked.
        internal static IList<AdbMdnsServiceRecord> Parse(
            byte[] packet, int length, string senderHost)
        {
            var records = new List<AdbMdnsServiceRecord>();
            try
            {
                if (packet == null || length < 12 || length > packet.Length ||
                    (packet[2] & 0x80) == 0)
                    return records;
                var questions = ReadUInt16(packet, length, 4);
                var answers = ReadUInt16(packet, length, 6) +
                    ReadUInt16(packet, length, 8) + ReadUInt16(packet, length, 10);
                var offset = 12;
                for (var index = 0; index < questions; index++)
                {
                    ReadName(packet, length, ref offset);
                    offset += 4;
                }
                for (var index = 0; index < answers; index++)
                {
                    var name = ReadName(packet, length, ref offset);
                    var type = ReadUInt16(packet, length, offset);
                    var timeToLive = ReadUInt16(packet, length, offset + 4) |
                        ReadUInt16(packet, length, offset + 6);
                    var size = ReadUInt16(packet, length, offset + 8);
                    offset += 10;
                    if (offset + size > length) throw new InvalidDataException();
                    // A zero lifetime announces that the service is going away.
                    if (type == ServiceRecordType && timeToLive != 0 && size >= 7 &&
                        name.EndsWith("." + ServiceName,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        var port = ReadUInt16(packet, length, offset + 4);
                        if (port > 0)
                            records.Add(new AdbMdnsServiceRecord(
                                name.Substring(0,
                                    name.Length - ServiceName.Length - 1),
                                ServiceType, senderHost, port));
                    }
                    offset += size;
                }
            }
            catch (InvalidDataException)
            {
                // Keep the complete records read before the damaged part.
            }
            return records;
        }

        private static int ReadUInt16(byte[] packet, int length, int offset)
        {
            if (offset < 0 || offset + 2 > length) throw new InvalidDataException();
            return (packet[offset] << 8) | packet[offset + 1];
        }

        private static string ReadName(byte[] packet, int length, ref int offset)
        {
            var labels = new List<string>();
            var position = offset;
            var jumps = 0;
            while (true)
            {
                if (position >= length) throw new InvalidDataException();
                int size = packet[position];
                if (size == 0)
                {
                    if (jumps == 0) offset = position + 1;
                    return string.Join(".", labels);
                }
                if ((size & 0xc0) == 0xc0)
                {
                    var target = ReadUInt16(packet, length, position) & 0x3fff;
                    if (jumps == 0) offset = position + 2;
                    if (++jumps > 20) throw new InvalidDataException();
                    position = target;
                    continue;
                }
                if (size > 63 || position + 1 + size > length || labels.Count > 64)
                    throw new InvalidDataException();
                labels.Add(Encoding.UTF8.GetString(packet, position + 1, size));
                position += size + 1;
            }
        }
    }
}
