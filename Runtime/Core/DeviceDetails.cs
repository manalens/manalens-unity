using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ManalensSdk
{
    /// <summary>
    /// Coarse device details (P-2893): the screen size and the system (OS
    /// version, GPU and CPU model, logical processors, memory). The engine
    /// layer reads them once, on the main thread, before Init(). Only model
    /// names and coarse numbers: no serial numbers, device IDs or driver
    /// versions. A value of null, "" or 0 is unknown and is not sent.
    /// </summary>
    public sealed class DeviceDetails
    {
        public const int OsVersionMaxLength = 64;
        public const int ModelNameMaxLength = 128;
        public const int MaxPixels = 100000;
        public const int MaxCpuCores = 1024;
        public const int MaxMemoryGb = 65536;

        /// <summary>The primary screen width in pixels (Unity: Screen.currentResolution.width).</summary>
        public int ScreenWidth;
        /// <summary>The primary screen height in pixels (Unity: Screen.currentResolution.height).</summary>
        public int ScreenHeight;
        /// <summary>The OS version only, for example 10.0.22631 (Unity: OsVersionFromUnity(SystemInfo.operatingSystem)).</summary>
        public string OsVersion;
        /// <summary>The GPU model name (Unity: SystemInfo.graphicsDeviceName).</summary>
        public string Gpu;
        /// <summary>The CPU model name (Unity: SystemInfo.processorType).</summary>
        public string Cpu;
        /// <summary>Logical processors (Unity: SystemInfo.processorCount).</summary>
        public int CpuCores;
        /// <summary>Physical memory in GB, rounded (Unity: MemoryGbFromMb(SystemInfo.systemMemorySize)).</summary>
        public int MemoryGb;

        // A version in parentheses, for example the build of "Windows 11  (10.0.22631) 64bit".
        static readonly Regex ParenthesizedVersion = new Regex(@"\((\d+(?:\.\d+)+)\)", RegexOptions.CultureInvariant);
        // The first number that stands alone: "14.5.0" in "Mac OS X 14.5.0", not the "64" of "64bit".
        static readonly Regex FirstVersion = new Regex(@"(?<![\w.\-])(\d+(?:\.\d+)*)(?![\w\-]|\.\d)", RegexOptions.CultureInvariant);

        /// <summary>
        /// The version part of UnityEngine.SystemInfo.operatingSystem, or null
        /// when it has none. A version in parentheses wins (Windows: "Windows 11
        /// (10.0.22631) 64bit" gives 10.0.22631); else the first number that
        /// stands alone ("Mac OS X 14.5.0" gives 14.5.0, "Android OS 14 / API-34
        /// (...)" gives 14, "iOS 17.5.1" gives 17.5.1, "Linux 6.5 Ubuntu 22.04
        /// 64bit" gives 6.5, the kernel).
        /// </summary>
        public static string OsVersionFromUnity(string operatingSystem)
        {
            if (string.IsNullOrEmpty(operatingSystem)) return null;
            var match = ParenthesizedVersion.Match(operatingSystem);
            if (!match.Success) match = FirstVersion.Match(operatingSystem);
            return match.Success ? match.Groups[1].Value : null;
        }

        /// <summary>Memory in GB from megabytes (Unity: SystemInfo.systemMemorySize), rounded to the nearest integer. 0: unknown.</summary>
        public static int MemoryGbFromMb(long megabytes)
        {
            if (megabytes <= 0) return 0;
            var gb = Math.Round(megabytes / 1024.0, MidpointRounding.AwayFromZero);
            return gb > MaxMemoryGb ? 0 : (int)gb;
        }

        /// <summary>The context.screen keys (width, height), or null when none is known.</summary>
        internal List<KeyValuePair<string, object>> ScreenValues()
        {
            var values = new List<KeyValuePair<string, object>>();
            if (ScreenWidth >= 1 && ScreenWidth <= MaxPixels) values.Add(new KeyValuePair<string, object>("width", ScreenWidth));
            if (ScreenHeight >= 1 && ScreenHeight <= MaxPixels) values.Add(new KeyValuePair<string, object>("height", ScreenHeight));
            return values.Count > 0 ? values : null;
        }

        /// <summary>The context.system keys (os_version, gpu, cpu, cpu_cores, memory_gb), or null when none is known.</summary>
        internal List<KeyValuePair<string, object>> SystemValues()
        {
            var values = new List<KeyValuePair<string, object>>();
            var os = Clean(OsVersion, OsVersionMaxLength);
            if (os != null) values.Add(new KeyValuePair<string, object>("os_version", os));
            var gpu = Clean(Gpu, ModelNameMaxLength);
            // Unity's GPU name without graphics (batch mode, -nographics, a server build).
            if (gpu != null && !string.Equals(gpu, "Null Device", StringComparison.OrdinalIgnoreCase)) values.Add(new KeyValuePair<string, object>("gpu", gpu));
            var cpu = Clean(Cpu, ModelNameMaxLength);
            if (cpu != null) values.Add(new KeyValuePair<string, object>("cpu", cpu));
            if (CpuCores >= 1 && CpuCores <= MaxCpuCores) values.Add(new KeyValuePair<string, object>("cpu_cores", CpuCores));
            if (MemoryGb >= 1 && MemoryGb <= MaxMemoryGb) values.Add(new KeyValuePair<string, object>("memory_gb", MemoryGb));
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
