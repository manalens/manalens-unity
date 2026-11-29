using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ManalensSdk
{
    /// <summary>
    /// Coarse device details (P-2893): the screen size and the system (the
    /// major OS version, the GPU model, the band of logical processors, and
    /// the band of memory). The engine layer reads them once, on the main
    /// thread, before Init(). The values are coarse so that they cannot help
    /// to fingerprint a player: no CPU name, no exact core count, no exact
    /// memory, no OS build, no serial numbers, device IDs or driver versions.
    /// A value of null, "" or 0 is unknown and is not sent.
    /// </summary>
    public sealed class DeviceDetails
    {
        public const int ModelNameMaxLength = 128;
        public const int MaxPixels = 100000;

        /// <summary>The bands of logical processors (sdks/SPEC.md "Device details").</summary>
        public static readonly int[] CpuCoresBands = { 1, 4, 6, 8, 12, 16 };
        /// <summary>The bands of physical memory in GB (sdks/SPEC.md "Device details").</summary>
        public static readonly int[] MemoryGbBands = { 1, 4, 8, 12, 16, 24, 32, 64 };

        /// <summary>The primary screen width in pixels (Unity: Screen.currentResolution.width).</summary>
        public int ScreenWidth;
        /// <summary>The primary screen height in pixels (Unity: Screen.currentResolution.height).</summary>
        public int ScreenHeight;
        /// <summary>The major OS version, for example 11 or 10.15 (Unity: OsVersionFromUnity(SystemInfo.operatingSystem)). Another form is not sent.</summary>
        public string OsVersion;
        /// <summary>The GPU model name (Unity: SystemInfo.graphicsDeviceName).</summary>
        public string Gpu;
        /// <summary>Logical processors (Unity: SystemInfo.processorCount). The SDK sends its band (CpuCoresBand).</summary>
        public int CpuCores;
        /// <summary>Physical memory in GB, rounded (Unity: MemoryGbFromMb(SystemInfo.systemMemorySize)). The SDK sends its band (MemoryGbBand).</summary>
        public int MemoryGb;

        // A version in parentheses, for example the build of "Windows 11  (10.0.22631) 64bit".
        static readonly Regex ParenthesizedVersion = new Regex(@"\((\d+(?:\.\d+)+)\)", RegexOptions.CultureInvariant);
        // The first number that stands alone: "14.5.0" in "Mac OS X 14.5.0", not the "64" of "64bit".
        static readonly Regex FirstVersion = new Regex(@"(?<![\w.\-])(\d+(?:\.\d+)*)(?![\w\-]|\.\d)", RegexOptions.CultureInvariant);
        // The numbers at the start of a version: "6.5.0" of "6.5.0-41-generic".
        static readonly Regex LeadingNumbers = new Regex(@"^\d+(?:\.\d+)*", RegexOptions.CultureInvariant);
        // The only os_version form that the collector accepts.
        static readonly Regex CoarseOsVersion = new Regex(@"^[0-9]{1,5}(\.[0-9]{1,3})?$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The major OS version from UnityEngine.SystemInfo.operatingSystem, or
        /// null when it has none. The version is the one in parentheses
        /// (Windows: "Windows 11  (10.0.22631) 64bit"), else the first number
        /// that stands alone ("Mac OS X 14.5.0", "Linux 6.5 Ubuntu 22.04 64bit",
        /// "Android OS 14 / API-34 (...)", "iOS 17.5.1"). Then MajorOsVersion
        /// keeps only the major part: 11, 14, 6.5, 14, 17.
        /// </summary>
        public static string OsVersionFromUnity(string operatingSystem)
        {
            if (string.IsNullOrEmpty(operatingSystem)) return null;
            var match = ParenthesizedVersion.Match(operatingSystem);
            if (!match.Success) match = FirstVersion.Match(operatingSystem);
            if (!match.Success) return null;
            var os = operatingSystem.TrimStart();
            var platform = os.StartsWith("Windows", StringComparison.OrdinalIgnoreCase) ? "windows"
                : os.StartsWith("Mac OS", StringComparison.OrdinalIgnoreCase) || os.StartsWith("macOS", StringComparison.OrdinalIgnoreCase) ? "macos"
                : os.StartsWith("Linux", StringComparison.OrdinalIgnoreCase) ? "linux"
                : "other";
            return MajorOsVersion(platform, match.Groups[1].Value);
        }

        /// <summary>
        /// The major OS version (sdks/SPEC.md "Device details"), or null when
        /// the version does not give a match. platform is "windows", "macos",
        /// "linux", or another name. Windows: a build (the third number) of
        /// 22000 or more is 11, else the first number. macOS: the first number,
        /// or the first two when the first is 10. Linux: the first two numbers
        /// of the kernel version. Others: the first number.
        /// </summary>
        public static string MajorOsVersion(string platform, string version)
        {
            if (string.IsNullOrEmpty(version)) return null;
            var match = LeadingNumbers.Match(version.Trim());
            if (!match.Success) return null;
            var parts = match.Value.Split('.');
            string major;
            switch (platform)
            {
                case "windows":
                    major = parts.Length >= 3 && long.TryParse(parts[2], out var build) && build >= 22000 ? "11" : parts[0];
                    break;
                case "macos":
                    major = parts[0] == "10" && parts.Length >= 2 ? parts[0] + "." + parts[1] : parts[0];
                    break;
                case "linux":
                    major = parts.Length >= 2 ? parts[0] + "." + parts[1] : null;
                    break;
                default:
                    major = parts[0];
                    break;
            }
            return major != null && CoarseOsVersion.IsMatch(major) ? major : null;
        }

        /// <summary>The band of logical processors: the largest of 1, 4, 6, 8, 12, 16 that is not more than count. 0: unknown.</summary>
        public static int CpuCoresBand(int count) => Band(count, CpuCoresBands);

        /// <summary>The band of memory: gb rounded to the nearest GB, then the largest of 1, 4, 8, 12, 16, 24, 32, 64 that is not more than it. 0: unknown (also when it rounds to 0).</summary>
        public static int MemoryGbBand(double gb)
        {
            if (double.IsNaN(gb) || gb <= 0) return 0;
            var rounded = Math.Round(gb, MidpointRounding.AwayFromZero);
            return rounded >= int.MaxValue ? MemoryGbBands[MemoryGbBands.Length - 1] : Band((int)rounded, MemoryGbBands);
        }

        static int Band(int value, int[] bands)
        {
            if (value < 1) return 0;
            var band = bands[0];
            foreach (var b in bands) if (b <= value) band = b;
            return band;
        }

        /// <summary>Memory in GB from megabytes (Unity: SystemInfo.systemMemorySize), rounded to the nearest integer. 0: unknown.</summary>
        public static int MemoryGbFromMb(long megabytes)
        {
            if (megabytes <= 0) return 0;
            var gb = Math.Round(megabytes / 1024.0, MidpointRounding.AwayFromZero);
            return gb > int.MaxValue ? int.MaxValue : (int)gb;
        }

        /// <summary>The context.screen keys (width, height), or null when none is known.</summary>
        internal List<KeyValuePair<string, object>> ScreenValues()
        {
            var values = new List<KeyValuePair<string, object>>();
            if (ScreenWidth >= 1 && ScreenWidth <= MaxPixels) values.Add(new KeyValuePair<string, object>("width", ScreenWidth));
            if (ScreenHeight >= 1 && ScreenHeight <= MaxPixels) values.Add(new KeyValuePair<string, object>("height", ScreenHeight));
            return values.Count > 0 ? values : null;
        }

        /// <summary>The context.system keys (os_version, gpu, cpu_cores, memory_gb), or null when none is known.</summary>
        internal List<KeyValuePair<string, object>> SystemValues()
        {
            var values = new List<KeyValuePair<string, object>>();
            var os = OsVersion?.Trim();
            if (!string.IsNullOrEmpty(os) && CoarseOsVersion.IsMatch(os)) values.Add(new KeyValuePair<string, object>("os_version", os));
            var gpu = Clean(Gpu, ModelNameMaxLength);
            // Unity's GPU name without graphics (batch mode, -nographics, a server build).
            if (gpu != null && !string.Equals(gpu, "Null Device", StringComparison.OrdinalIgnoreCase)) values.Add(new KeyValuePair<string, object>("gpu", gpu));
            var cores = CpuCoresBand(CpuCores);
            if (cores > 0) values.Add(new KeyValuePair<string, object>("cpu_cores", cores));
            var memory = MemoryGbBand(MemoryGb);
            if (memory > 0) values.Add(new KeyValuePair<string, object>("memory_gb", memory));
            return values.Count > 0 ? values : null;
        }

        /// <summary>
        /// Control characters become spaces (the collector refuses them), then
        /// the text is trimmed and cut to max characters (not inside a
        /// surrogate pair). Null when nothing is left.
        /// </summary>
        public static string Clean(string value, int max)
        {
            if (value == null) return null;
            var sb = new StringBuilder(value.Length);
            foreach (var c in value) sb.Append(char.IsControl(c) ? ' ' : c);
            var text = sb.ToString().Trim();
            if (text.Length > max)
            {
                var length = char.IsHighSurrogate(text[max - 1]) ? max - 1 : max;
                text = text.Substring(0, length).TrimEnd();
            }
            return text.Length > 0 ? text : null;
        }
    }
}
