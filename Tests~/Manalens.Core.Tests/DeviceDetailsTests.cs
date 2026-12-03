using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ManalensSdk;
using Xunit;

namespace Manalens.Tests
{
    /// <summary>
    /// context.screen, context.system and context.app.engine_version (P-2893,
    /// P-3028, sdks/SPEC.md "Device details").
    /// </summary>
    public class DeviceDetailsTests
    {
        const string FixedScreen = "{\"width\":1920,\"height\":1080,\"dpi\":96,\"refresh_rate\":144}";
        const string FixedSystem = "{\"os_version\":\"10.0.22631\",\"cpu\":\"AMD Ryzen 7 5800X 8-Core Processor\",\"cpu_arch\":\"x64\",\"cpu_cores\":16,\"memory_mb\":32768,\"gpu\":\"NVIDIA GeForce RTX 3060\",\"gpu_driver\":\"560.94\",\"vram_mb\":12288,\"graphics_api\":\"d3d12\"}";

        static List<JsonElement> Events(Device device)
        {
            var client = device.Launch();
            client.Track("level_complete");
            client.RequestFlush();
            client.Update();
            Assert.NotEmpty(device.Transport.AllEvents);
            return device.Transport.AllEvents.ToList();
        }

        static JsonElement Context(DeviceDetails details) => Events(new Device { DeviceDetails = details })[0].GetProperty("context");

        static JsonElement System(DeviceDetails details) => Context(details).GetProperty("system");

        static JsonElement Screen(DeviceDetails details) => Context(details).GetProperty("screen");

        [Theory]
        [InlineData("Windows 11  (10.0.22631) 64bit", "10.0.22631")]
        [InlineData("Windows 10  (10.0.19045) 64bit", "10.0.19045")]
        [InlineData("Windows 10  (10.0.22000) 64bit", "10.0.22000")]
        [InlineData("Windows 11  (10.0.26100.2033) 64bit", "10.0.26100")] // major.minor.build: no revision.
        [InlineData("Windows 7 Service Pack 1 (6.1.7601) 64bit", "6.1.7601")]
        [InlineData("Windows 10 64bit", "10")] // No build in parentheses: the first number.
        [InlineData("Mac OS X 14.5.0", "14.5.0")]
        [InlineData("Mac OS X 10.15.7", "10.15.7")]
        [InlineData("macOS 15.1", "15.1")]
        [InlineData("Linux 6.5 Ubuntu 22.04 64bit", "6.5")]
        [InlineData("Linux 6.1 SteamOS 3.6.19 64bit", "6.1")]
        [InlineData("Linux 6.5.0-41-generic", "6.5.0")] // The kernel without its suffix.
        [InlineData("Linux 6.1.52-valve16-1-neptune-61 64bit", "6.1.52")]
        [InlineData("Android OS 14 / API-34 (UP1A.231005.007/10754064)", "14")]
        [InlineData("Android OS 9 / API-28 (PPR1.180610.011/G960FXXU7DTAA)", "9")]
        [InlineData("Android OS 8.1.0 / API-27 (OPM1.171019.026/4565141)", "8.1.0")]
        [InlineData("iOS 17.5.1", "17.5.1")]
        [InlineData("iPadOS 17.5", "17.5")]
        [InlineData("Mac OS X 1234567.1", null)] // More than 6 digits: the collector refuses it.
        [InlineData("Linux 64bit", null)]
        [InlineData("Unknown", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void OsVersionFromUnityIsTheNumericVersion(string operatingSystem, string expected)
        {
            Assert.Equal(expected, DeviceDetails.OsVersionFromUnity(operatingSystem));
        }

        [Theory]
        [InlineData("X64", "x64")]
        [InlineData("X86", "x86")]
        [InlineData("Arm64", "arm64")]
        [InlineData("Arm", "arm")]
        [InlineData("Armv6", "arm")]
        [InlineData("Wasm", "other")]
        [InlineData("RiscV64", "other")]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void CpuArchFollowsTheSpecMapping(string architecture, string expected)
        {
            Assert.Equal(expected, DeviceDetails.CpuArchFromProcessArchitecture(architecture));
        }

        [Theory]
        [InlineData("Direct3D11", false, "d3d11")]
        [InlineData("Direct3D12", false, "d3d12")]
        [InlineData("XboxOneD3D12", false, "d3d12")]
        [InlineData("GameCoreXboxSeries", false, "d3d12")]
        [InlineData("Vulkan", false, "vulkan")]
        [InlineData("Metal", false, "metal")]
        [InlineData("OpenGLCore", false, "opengl")]
        [InlineData("OpenGLES3", false, "opengles")]
        [InlineData("OpenGLES2", false, "opengles")]
        [InlineData("OpenGLES3", true, "webgl2")] // A WebGL 2 player.
        [InlineData("OpenGLES2", true, "webgl")] // A WebGL 1 player.
        [InlineData("WebGPU", true, "webgpu")]
        [InlineData("Direct3D9", false, "other")]
        [InlineData("PlayStation5", false, "other")]
        [InlineData("Switch", false, "other")]
        [InlineData("Null", false, null)] // No graphics: not sent.
        [InlineData("", false, null)]
        [InlineData(null, false, null)]
        public void GraphicsApiFollowsTheSpecMapping(string deviceType, bool web, string expected)
        {
            Assert.Equal(expected, DeviceDetails.GraphicsApiFromUnity(deviceType, web));
        }

        [Theory]
        [InlineData("2022.3.18f1", "2022.3.18f1")]
        [InlineData("6000.0.23f1", "6000.0.23f1")]
        [InlineData(" 2021.3.45f1 ", "2021.3.45f1")]
        [InlineData("2023.1.0a1 Personal", "2023.1.0a1 Personal")]
        [InlineData("2022.3.18f1-custom_build+7", "2022.3.18f1-custom_build+7")]
        [InlineData("2022.3.18f1\n", "2022.3.18f1")] // Trimmed.
        [InlineData("2022.3.18f1 (abc)", null)] // Parentheses are not allowed.
        [InlineData("2022.3\t18f1", null)]
        [InlineData("123456789012345678901234567890123", null)] // 33 characters: left out, not cut.
        [InlineData("", null)]
        [InlineData(null, null)]
        public void EngineVersionIsValidatedNotCut(string value, string expected)
        {
            Assert.Equal(expected, DeviceDetails.EngineVersion(value));
        }

        [Fact]
        public void EveryEventHasTheFixedScreenAndSystemAtTheEndOfTheContext()
        {
            foreach (var e in Events(new Device()))
            {
                var context = e.GetProperty("context");
                var keys = context.EnumerateObject().Select(p => p.Name).ToArray();
                Assert.Equal(new[] { "screen", "system" }, keys.Skip(keys.Length - 2));
                Assert.Equal(FixedScreen, context.GetProperty("screen").GetRawText());
                Assert.Equal(FixedSystem, context.GetProperty("system").GetRawText());
            }
        }

        [Fact]
        public void EveryEventHasTheEngineVersionAfterTheEngine()
        {
            foreach (var e in Events(new Device()))
            {
                var app = e.GetProperty("context").GetProperty("app");
                Assert.Equal(new[] { "platform", "engine", "engine_version" }, app.EnumerateObject().Select(p => p.Name).Take(3).ToArray());
                Assert.Equal("2022.3.18f1", app.Str("engine_version"));
            }
        }

        [Fact]
        public void AWrongOrMissingEngineVersionIsLeftOut()
        {
            foreach (var e in Events(new Device { EngineVersion = "2022.3.18f1 <beta>" }))
                Assert.False(e.GetProperty("context").GetProperty("app").TryGetProperty("engine_version", out _));
            foreach (var e in Events(new Device { EngineVersion = null }))
                Assert.False(e.GetProperty("context").GetProperty("app").TryGetProperty("engine_version", out _));
        }

        [Fact]
        public void NoDetailsSendsNoScreenOrSystem()
        {
            foreach (var e in Events(new Device { DeviceDetails = null }))
            {
                Assert.False(e.GetProperty("context").TryGetProperty("screen", out _));
                Assert.False(e.GetProperty("context").TryGetProperty("system", out _));
            }
        }

        [Fact]
        public void UnknownValuesAreLeftOutAndAnEmptyObjectIsNotSent()
        {
            var details = new DeviceDetails
            {
                ScreenWidth = 0, ScreenHeight = -5, ScreenDpi = 0, RefreshRate = double.NaN,
                OsVersion = "  ", Cpu = " \t ", CpuArch = "", CpuCores = 0, MemoryMb = 0,
                Gpu = "Null Device", GpuDriver = "", VramMb = 0, GraphicsApi = null, DeviceModel = "\n",
            };
            foreach (var e in Events(new Device { DeviceDetails = details }))
            {
                Assert.False(e.GetProperty("context").TryGetProperty("screen", out _));
                Assert.False(e.GetProperty("context").TryGetProperty("system", out _));
            }
        }

        [Fact]
        public void ValuesOutsideTheCollectorRangesAreLeftOut()
        {
            var details = new DeviceDetails
            {
                ScreenWidth = 100001, ScreenHeight = 1080, ScreenDpi = 10001, RefreshRate = 1000.01,
                OsVersion = "Windows 11", CpuArch = "amd64", CpuCores = 1025, MemoryMb = 16777217,
                VramMb = 1048577, GraphicsApi = "directx",
            };
            Assert.Equal("{\"height\":1080}", Screen(details).GetRawText());
            Assert.False(Context(details).TryGetProperty("system", out _));
            details = new DeviceDetails { ScreenWidth = 100000, ScreenDpi = 10000, RefreshRate = 1000, CpuCores = 1024, MemoryMb = 16777216, VramMb = 1048576 };
            Assert.Equal("{\"width\":100000,\"dpi\":10000,\"refresh_rate\":1000}", Screen(details).GetRawText());
            Assert.Equal("{\"cpu_cores\":1024,\"memory_mb\":16777216,\"vram_mb\":1048576}", System(details).GetRawText());
        }

        [Fact]
        public void DpiIsAnIntegerAndTheRefreshRateHasAtMostTwoDecimals()
        {
            Assert.Equal("{\"dpi\":402,\"refresh_rate\":59.94}", Screen(new DeviceDetails { ScreenDpi = 401.6, RefreshRate = 59.94005994 }).GetRawText());
            Assert.Equal("{\"dpi\":96,\"refresh_rate\":143.86}", Screen(new DeviceDetails { ScreenDpi = 96, RefreshRate = 143.856 }).GetRawText());
            Assert.False(Context(new DeviceDetails { ScreenDpi = 0.4, RefreshRate = 0.994 }).TryGetProperty("screen", out _));
        }

        [Fact]
        public void ExactValuesAreSentAsGiven()
        {
            var details = new DeviceDetails { OsVersion = "14.5.0", Cpu = "Apple M2 Pro", CpuArch = "arm64", CpuCores = 13, MemoryMb = 16277, Gpu = "Apple M2 Pro", VramMb = 10923, GraphicsApi = "metal" };
            Assert.Equal("{\"os_version\":\"14.5.0\",\"cpu\":\"Apple M2 Pro\",\"cpu_arch\":\"arm64\",\"cpu_cores\":13,\"memory_mb\":16277,\"gpu\":\"Apple M2 Pro\",\"vram_mb\":10923,\"graphics_api\":\"metal\"}", System(details).GetRawText());
        }

        [Fact]
        public void TheDeviceModelIsTheLastKey()
        {
            var details = Device.FixedDeviceDetails();
            details.DeviceModel = "Pixel 8";
            var system = System(details);
            Assert.Equal("device_model", system.EnumerateObject().Last().Name);
            Assert.Equal("Pixel 8", system.Str("device_model"));
        }

        [Fact]
        public void TextIsCleanedTrimmedAndCut()
        {
            var details = new DeviceDetails
            {
                OsVersion = " 14 ",
                Cpu = new string('c', 127) + "😀", // A surrogate pair across the limit is not split.
                Gpu = "\tAMD Radeon\nRX 7900 XTX  ",
                GpuDriver = new string('d', 70),
                DeviceModel = "iPhone15,2\u0000" + new string('m', 70),
            };
            var system = System(details);
            Assert.Equal("14", system.Str("os_version"));
            Assert.Equal(new string('c', 127), system.Str("cpu"));
            Assert.Equal("AMD Radeon RX 7900 XTX", system.Str("gpu"));
            Assert.Equal(new string('d', 64), system.Str("gpu_driver"));
            Assert.Equal(64, system.Str("device_model").Length);
            Assert.StartsWith("iPhone15,2 m", system.Str("device_model"));
            details.Cpu = new string('x', 200);
            details.Gpu = new string('g', 200);
            system = System(details);
            Assert.Equal(128, system.Str("cpu").Length);
            Assert.Equal(128, system.Str("gpu").Length);
        }

        [Fact]
        public void TheDetailsAreReadOnceAtInit()
        {
            var device = new Device();
            var client = device.Launch();
            device.DeviceDetails.Gpu = "Changed";
            device.DeviceDetails.ScreenWidth = 800;
            device.DeviceDetails.MemoryMb = 1024;
            client.Track("level_complete");
            client.RequestFlush();
            client.Update();
            Assert.All(device.Transport.AllEvents, e =>
            {
                Assert.Equal(FixedScreen, e.GetProperty("context").GetProperty("screen").GetRawText());
                Assert.Equal(FixedSystem, e.GetProperty("context").GetProperty("system").GetRawText());
            });
        }

        [Fact]
        public void BeforeSendSeesTheDetailsButCannotChangeThem()
        {
            object height = null, memory = null, engineVersion = null;
            var device = new Device();
            var client = device.Launch(Device.Options(o => o.BeforeSend = e =>
            {
                var context = (Dictionary<string, object>)e["context"];
                var screen = (Dictionary<string, object>)context["screen"];
                height = screen["height"];
                memory = ((Dictionary<string, object>)context["system"])["memory_mb"];
                engineVersion = ((Dictionary<string, object>)context["app"])["engine_version"];
                screen["width"] = 1;
                context["system"] = new Dictionary<string, object> { ["cpu"] = "Changed" };
                return e;
            }));
            client.Track("level_complete");
            client.RequestFlush();
            client.Update();
            Assert.Equal(1080, height);
            Assert.Equal(32768L, memory);
            Assert.Equal("2022.3.18f1", engineVersion);
            Assert.Contains("level_complete", device.Transport.Names);
            Assert.All(device.Transport.AllEvents, e =>
            {
                Assert.Equal(FixedScreen, e.GetProperty("context").GetProperty("screen").GetRawText());
                Assert.Equal(FixedSystem, e.GetProperty("context").GetProperty("system").GetRawText());
            });
        }

        [Fact]
        public void BeforeSendCannotChangeTheEngineVersion()
        {
            var device = new Device();
            var client = device.Launch(Device.Options(o => o.BeforeSend = e =>
            {
                ((Dictionary<string, object>)((Dictionary<string, object>)e["context"])["app"])["engine_version"] = "1.0";
                if ((e.TryGetValue("event", out var name) ? name as string : null) == "level_complete") e["event"] = "renamed";
                return e;
            }));
            client.Track("level_complete");
            client.RequestFlush();
            client.Update();
            // A changed context.app: the original event is sent.
            Assert.Contains("level_complete", device.Transport.Names);
            Assert.DoesNotContain("renamed", device.Transport.Names);
            Assert.All(device.Transport.AllEvents, e => Assert.Equal("2022.3.18f1", e.GetProperty("context").GetProperty("app").Str("engine_version")));
        }
    }
}
