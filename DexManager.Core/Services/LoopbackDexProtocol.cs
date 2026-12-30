using System;
using System.Globalization;
using System.Text.RegularExpressions;
using DexManager.Models;

namespace DexManager.Services
{
    // Only generated session tokens and parsed IDs cross the shell boundary.
    public static class LoopbackDexProtocol
    {
        public static string CreateRemotePath(string token)
        {
            if (token == null || !Regex.IsMatch(token, @"\A[a-f0-9]{32}\z"))
                throw new ArgumentException("Invalid loopback session token.", "token");
            return "/data/local/tmp/dxm-loopback-" + token + ".jar";
        }

        public static string BuildShellCommand(string token, bool keepPhoneActive = false,
            bool keepBluetoothAudio = false)
        {
            // Fixed literals in a fixed order; the helper rejects anything else.
            return "CLASSPATH=" + CreateRemotePath(token) +
                " app_process / com.dxmanager.loopback.Main " + token +
                (keepPhoneActive ? " keep-active" : string.Empty) +
                (keepBluetoothAudio ? " keep-bluetooth" : string.Empty);
        }

        // Fixed Bluetooth startup reasons the helper may report. Anything else is ignored.
        private static readonly string[] BluetoothInfoReasons =
        {
            "bluetooth_captured", "bluetooth_skip_no_selected_output", "bluetooth_window_ended",
            "bluetooth_skip_not_owned", "bluetooth_skip_other_output", "bluetooth_skip_disconnected",
            "bluetooth_skip_changed", "bluetooth_restore_requested", "bluetooth_restore_rejected"
        };

        internal static bool TryParseInfo(string line, out string reason)
        {
            reason = null;
            const string prefix = "DXM_LOOPBACK_INFO ";
            if (line == null || !line.StartsWith(prefix, StringComparison.Ordinal)) return false;
            var value = line.Substring(prefix.Length);
            if (Array.IndexOf(BluetoothInfoReasons, value) < 0) return false;
            reason = value;
            return true;
        }

        internal static string DescribeWarning(string line)
        {
            // Log only known fixed reasons, never protocol payloads.
            if (line == "DXM_LOOPBACK_WARN keep_active_unavailable")
                return "Loopback helper warning: keep_active_unavailable";
            if (line == "DXM_LOOPBACK_WARN bluetooth_unavailable")
                return "Loopback helper warning: bluetooth_unavailable";
            return "Loopback helper warning.";
        }

        public static bool TryParseReady(string line, out int displayId)
        {
            displayId = 0;
            if (line == null) return false;
            var match = Regex.Match(line, @"\ADXM_LOOPBACK_READY ([1-9][0-9]*)\z");
            return match.Success && int.TryParse(match.Groups[1].Value,
                NumberStyles.None, CultureInfo.InvariantCulture, out displayId);
        }

        public static ScrcpySettings CreateScrcpySettings(ScrcpySettings source)
        {
            if (source == null) throw new ArgumentNullException("source");
            ValidateAdditionalArguments(source.AdditionalArguments);
            var effective = AppSettings.CloneScrcpy(source);
            effective.TurnScreenOff = false;
            return effective;
        }

        public static void ValidateAdditionalArguments(string arguments)
        {
            // Reject power-control overrides, including getopt abbreviations
            // and combined short flags. The saved normal-mode preference stays intact.
            foreach (Match match in Regex.Matches(arguments ?? string.Empty,
                @"(?:[^\s""]|""[^""]*"")+"))
            {
                var token = match.Value.Replace("\"", string.Empty);
                var option = token.Split('=')[0];
                var reserved = new[] { "--turn-screen-off", "--power-off-on-close",
                    "--no-power-on" };
                var blocked = option.StartsWith("-", StringComparison.Ordinal) &&
                    !option.StartsWith("--", StringComparison.Ordinal) &&
                    option.IndexOf('S') >= 1;
                foreach (var name in reserved)
                    blocked |= option.Length > 2 &&
                        option.StartsWith("--", StringComparison.Ordinal) &&
                        name.StartsWith(option, StringComparison.Ordinal);
                if (blocked)
                    throw new InvalidOperationException(LocalizationService.Format(
                        "Error.Loopback.PowerArgument", token));
            }
        }
    }
}
