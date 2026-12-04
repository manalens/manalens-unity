using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace ManalensSdk
{
    /// <summary>
    /// Device details (P-2893, exact since P-3028): the screen and the system,
    /// as the engine gives them (sdks/SPEC.md "Device details"). The collector
    /// derives bands and readable dimensions from them. The engine layer reads
    /// them once, on the main thread, before Init(). Device facts only: no
    /// serial numbers, no hardware or advertising IDs, no MAC addresses, no
    /// IDFV or Android ID. A value of null, "" or 0 is unknown and is not sent,
    /// and so is a value outside the collector's range.
    /// </summary>
    public sealed class DeviceDetails
    {
        public const int MaxPixels = 100000;
        public const int MaxDpi = 10000;
        public const double MaxRefreshRate = 1000;
        public const int CpuMaxLength = 128;
        public const int GpuMaxLength = 128;
        public const int GpuDriverMaxLength = 64;
        public const int DeviceModelMaxLength = 64;
        public const int EngineVersionMaxLength = 32;
        public const int MaxCpuCores = 1024;
        public const long MaxMemoryMb = 16777216;
        public const long MaxVramMb = 1048576;

        /// <summary>The values of context.system.cpu_arch.</summary>
        public static readonly string[] CpuArchValues = { "x64", "x86", "arm64", "arm", "other" };
        /// <summary>The values of context.system.graphics_api.</summary>
        public static readonly string[] GraphicsApiValues = { "d3d11", "d3d12", "vulkan", "metal", "opengl", "opengles", "webgl", "webgl2", "webgpu", "other" };

        /// <summary>The primary screen width in pixels (Unity: Display.main.systemWidth, else Screen.currentResolution.width).</summary>
        public int ScreenWidth;
        /// <summary>The primary screen height in pixels (Unity: Display.main.systemHeight, else Screen.currentResolution.height).</summary>
        public int ScreenHeight;
        /// <summary>The screen DPI (Unity: Screen.dpi). Sent rounded to an integer, 1 to 10000.</summary>
        public double ScreenDpi;
        /// <summary>The refresh rate in Hz (Unity: Screen.currentResolution.refreshRateRatio). Sent with at most two decimals, 1 to 1000.</summary>
        public double RefreshRate;
        /// <summary>The numeric OS version, for example 10.0.22631 (Unity: OsVersionFromUnity(SystemInfo.operatingSystem)). Another form is not sent.</summary>
        public string OsVersion;
        /// <summary>The CPU model name (Unity: SystemInfo.processorType).</summary>
        public string Cpu;
        /// <summary>x64, x86, arm64, arm or other (Unity: CpuArchFromProcessArchitecture(RuntimeInformation.ProcessArchitecture)).</summary>
        public string CpuArch;
        /// <summary>Logical processors (Unity: SystemInfo.processorCount).</summary>
        public int CpuCores;
        /// <summary>Physical memory in MB (Unity: SystemInfo.systemMemorySize).</summary>
        public long MemoryMb;
        /// <summary>The GPU model name (Unity: SystemInfo.graphicsDeviceName). "Null Device" is not sent.</summary>
        public string Gpu;
        /// <summary>The GPU driver version. Unity gives none; a custom engine layer and the tests may set it.</summary>
        public string GpuDriver;
        /// <summary>Dedicated video memory in MB (Unity: SystemInfo.graphicsMemorySize).</summary>
        public long VramMb;
        /// <summary>One of GraphicsApiValues (Unity: GraphicsApiFromUnity(SystemInfo.graphicsDeviceType)).</summary>
        public string GraphicsApi;
        /// <summary>The device model on Android and iOS (Unity: SystemInfo.deviceModel). The Unity layer leaves it null on other platforms.</summary>
        public string DeviceModel;

        // A version in parentheses: the build of "Windows 11  (10.0.22631) 64bit".
        static readonly Regex ParenthesizedVersion = new Regex(@"\((\d+(?:\.\d+)+)\)", RegexOptions.CultureInvariant);
        // The first number that stands alone: "14.5.0" in "Mac OS X 14.5.0", "6.5.0" in "Linux 6.5.0-41-generic",
        // not the "64" of "64bit" and not the "34" of "API-34".
        static readonly Regex FirstVersion = new Regex(@"(?<![\w.\-])(\d+(?:\.\d+)*)(?![\w]|\.\d)", RegexOptions.CultureInvariant);
        // The os_version form that the collector accepts.
        static readonly Regex OsVersionPattern = new Regex(@"^[0-9]{1,6}(\.[0-9]{1,6}){0,3}$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The numeric OS version from UnityEngine.SystemInfo.operatingSystem
        /// (sdks/SPEC.md "OS version rules"), or null when it has none.
        /// Windows: the version in parentheses as major.minor.build
        /// ("Windows 11  (10.0.22631) 64bit" is 10.0.22631). Other systems: the
        /// first number that stands alone, without a suffix ("Mac OS X 14.5.0"
        /// is 14.5.0, "Linux 6.5.0-41-generic" is 6.5.0, "Android OS 14 /
        /// API-34 (...)" is 14, "iOS 17.5.1" is 17.5.1). A version that does
        /// not match the collector's pattern is null.
        /// </summary>
        public static string OsVersionFromUnity(string operatingSystem)
        {
            if (string.IsNullOrEmpty(operatingSystem)) return null;
            var windows = operatingSystem.TrimStart().StartsWith("Windows", StringComparison.OrdinalIgnoreCase);
            Match match = null;
            if (windows) match = ParenthesizedVersion.Match(operatingSystem);
            if (match == null || !match.Success) match = FirstVersion.Match(operatingSystem);
            if (!match.Success) return null;
            var version = match.Groups[1].Value;
            if (windows)
            {
                // major.minor.build: no fourth part (a revision).
                var parts = version.Split('.');
                if (parts.Length > 3) version = string.Join(".", parts, 0, 3);
            }
            return OsVersionPattern.IsMatch(version) ? version : null;
        }

        /// <summary>
        /// cpu_arch from the name of System.Runtime.InteropServices.Architecture
        /// (RuntimeInformation.ProcessArchitecture): X64 is x64, X86 is x86,
        /// Arm64 is arm64, Arm and Armv6 are arm, any other (Wasm and others)
        /// is other. Null or empty: null (not sent).
        /// </summary>
        public static string CpuArchFromProcessArchitecture(string architecture)
        {
            if (string.IsNullOrWhiteSpace(architecture)) return null;
            switch (architecture.Trim().ToLowerInvariant())
            {
                case "x64": return "x64";
                case "x86": return "x86";
                case "arm64": return "arm64";
                case "arm":
                case "armv6": return "arm";
                default: return "other";
            }
        }

        /// <summary>
        /// graphics_api from the name of UnityEngine.Rendering.GraphicsDeviceType
        /// (SystemInfo.graphicsDeviceType). Direct3D11 is d3d11; Direct3D12 and
        /// the Xbox Direct3D 12 types are d3d12; Vulkan, Metal and WebGPU keep
        /// their name; OpenGLCore (and the old OpenGL2) is opengl; OpenGLES2 and
        /// OpenGLES3 are opengles, but in a WebGL player (web true) they are
        /// webgl (WebGL 1) and webgl2 (WebGL 2). Null is null (not sent); any
        /// other is other.
        /// </summary>
        public static string GraphicsApiFromUnity(string deviceType, bool web)
        {
            if (string.IsNullOrWhiteSpace(deviceType)) return null;
            switch (deviceType.Trim())
            {
                case "Null": return null;
                case "Direct3D11": return "d3d11";
                case "Direct3D12":
                case "XboxOneD3D12":
                case "GameCoreXboxOne":
                case "GameCoreXboxSeries": return "d3d12";
                case "Vulkan": return "vulkan";
                case "Metal": return "metal";
                case "WebGPU": return "webgpu";
                case "OpenGLCore":
                case "OpenGL2": return "opengl";
                case "OpenGLES2": return web ? "webgl" : "opengles";
                case "OpenGLES3": return web ? "webgl2" : "opengles";
                default: return "other";
            }
        }

        /// <summary>
        /// context.app.engine_version: 1 to 32 characters of A-Z a-z 0-9 . _ + -
        /// and space, after a trim (Unity: Application.unityVersion, for example
        /// 2022.3.18f1). Null for any other value: it is not sent.
        /// </summary>
        public static string EngineVersion(string value)
        {
            var text = value?.Trim();
            if (string.IsNullOrEmpty(text) || text.Length > EngineVersionMaxLength) return null;
            foreach (var c in text)
            {
                var ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '+' || c == '-' || c == ' ';
                if (!ok) return null;
            }
            return text;
        }

        /// <summary>The context.screen keys (width, height, dpi, refresh_rate), or null when none is known.</summary>
        internal List<KeyValuePair<string, object>> ScreenValues()
        {
            var values = new List<KeyValuePair<string, object>>();
            if (ScreenWidth >= 1 && ScreenWidth <= MaxPixels) values.Add(Pair("width", ScreenWidth));
            if (ScreenHeight >= 1 && ScreenHeight <= MaxPixels) values.Add(Pair("height", ScreenHeight));
            if (!double.IsNaN(ScreenDpi) && !double.IsInfinity(ScreenDpi))
            {
                var dpi = Math.Round(ScreenDpi, MidpointRounding.AwayFromZero);
                if (dpi >= 1 && dpi <= MaxDpi) values.Add(Pair("dpi", (int)dpi));
            }
            if (!double.IsNaN(RefreshRate) && !double.IsInfinity(RefreshRate))
            {
                var hz = Math.Round(RefreshRate, 2, MidpointRounding.AwayFromZero);
                if (hz >= 1 && hz <= MaxRefreshRate) values.Add(Pair("refresh_rate", hz));
            }
            return values.Count > 0 ? values : null;
        }

        /// <summary>
        /// The context.system keys (os_version, cpu, cpu_arch, cpu_cores,
        /// memory_mb, gpu, gpu_driver, vram_mb, graphics_api, device_model), or
        /// null when none is known.
        /// </summary>
        internal List<KeyValuePair<string, object>> SystemValues()
        {
            var values = new List<KeyValuePair<string, object>>();
            var os = OsVersion?.Trim();
            if (!string.IsNullOrEmpty(os) && OsVersionPattern.IsMatch(os)) values.Add(Pair("os_version", os));
            var cpu = Clean(Cpu, CpuMaxLength);
            if (cpu != null) values.Add(Pair("cpu", cpu));
            var arch = CpuArch?.Trim();
            if (!string.IsNullOrEmpty(arch) && Array.IndexOf(CpuArchValues, arch) >= 0) values.Add(Pair("cpu_arch", arch));
            if (CpuCores >= 1 && CpuCores <= MaxCpuCores) values.Add(Pair("cpu_cores", CpuCores));
            if (MemoryMb >= 1 && MemoryMb <= MaxMemoryMb) values.Add(Pair("memory_mb", MemoryMb));
            var gpu = Clean(Gpu, GpuMaxLength);
            // Unity's GPU name without graphics (batch mode, -nographics, a server build).
            if (gpu != null && !string.Equals(gpu, "Null Device", StringComparison.OrdinalIgnoreCase)) values.Add(Pair("gpu", gpu));
            var driver = Clean(GpuDriver, GpuDriverMaxLength);
            if (driver != null) values.Add(Pair("gpu_driver", driver));
            if (VramMb >= 1 && VramMb <= MaxVramMb) values.Add(Pair("vram_mb", VramMb));
            var api = GraphicsApi?.Trim();
            if (!string.IsNullOrEmpty(api) && Array.IndexOf(GraphicsApiValues, api) >= 0) values.Add(Pair("graphics_api", api));
            var model = Clean(DeviceModel, DeviceModelMaxLength);
            if (model != null) values.Add(Pair("device_model", model));
            return values.Count > 0 ? values : null;
        }

        static KeyValuePair<string, object> Pair(string key, object value) => new KeyValuePair<string, object>(key, value);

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
