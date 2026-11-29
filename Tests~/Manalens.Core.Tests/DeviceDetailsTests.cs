using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using ManalensSdk;
using Xunit;

namespace Manalens.Tests
{
    /// <summary>context.screen and context.system (P-2893, sdks/SPEC.md "Device details").</summary>
    public class DeviceDetailsTests
    {
        static List<JsonElement> Events(Device device)
        {
            var client = device.Launch();
            client.Track("level_complete");
            client.RequestFlush();
            client.Update();
            Assert.NotEmpty(device.Transport.AllEvents);
            return device.Transport.AllEvents.ToList();
        }

        [Theory]
        [InlineData("Windows 11  (10.0.22631) 64bit", "11")]
        [InlineData("Windows 10  (10.0.22000) 64bit", "11")] // The first Windows 11 build.
        [InlineData("Windows 10  (10.0.19045) 64bit", "10")]
        [InlineData("Windows 7 Service Pack 1 (6.1.7601) 64bit", "6")]
        [InlineData("Mac OS X 14.5.0", "14")]
        [InlineData("Mac OS X 10.15.7", "10.15")]
        [InlineData("macOS 15.1", "15")]
        [InlineData("Linux 6.5 Ubuntu 22.04 64bit", "6.5")]
        [InlineData("Linux 6.1 SteamOS 3.6.19 64bit", "6.1")]
        [InlineData("Ubuntu 22.04.4 LTS", "22")]
        [InlineData("Android OS 14 / API-34 (UP1A.231005.007/10754064)", "14")]
        [InlineData("Android OS 9 / API-28 (PPR1.180610.011/G960FXXU7DTAA)", "9")]
        [InlineData("iOS 17.5.1", "17")]
        [InlineData("iPadOS 17.5", "17")]
        [InlineData("Linux 64bit", null)]
        [InlineData("Unknown", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void OsVersionFromUnityKeepsOnlyTheMajorVersion(string operatingSystem, string expected)
        {
            Assert.Equal(expected, DeviceDetails.OsVersionFromUnity(operatingSystem));
        }

        [Theory]
        [InlineData("windows", "10.0.19045", "10")]
        [InlineData("windows", "10.0.22631", "11")]
        [InlineData("windows", "10.0.21999", "10")]
        [InlineData("windows", "10.0.22000", "11")]
        [InlineData("windows", "10.0", "10")]
        [InlineData("windows", "6.1.7601", "6")]
        [InlineData("macos", "10.15.7", "10.15")]
        [InlineData("macos", "14.5", "14")]
        [InlineData("macos", "14.5.0", "14")]
        [InlineData("macos", "10", "10")]
        [InlineData("linux", "6.5.0-41-generic", "6.5")]
        [InlineData("linux", "6.1.52-valve16-1-neptune-61", "6.1")]
        [InlineData("linux", "6", null)] // Linux needs two numbers.
        [InlineData("android", "14", "14")]
        [InlineData("ios", "17.5.1", "17")]
        [InlineData("windows", " 10.0.22631 ", "11")]
        [InlineData("windows", "123456.0.1", null)] // More than 5 digits: the collector refuses it.
        [InlineData("macos", "10.1234", null)]
        [InlineData("linux", "unknown", null)]
        [InlineData("windows", "", null)]
        [InlineData("windows", null, null)]
        public void MajorOsVersionFollowsTheSpecRules(string platform, string version, string expected)
        {
            Assert.Equal(expected, DeviceDetails.MajorOsVersion(platform, version));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(-2, 0)]
        [InlineData(1, 1)]
        [InlineData(2, 1)]
        [InlineData(3, 1)]
        [InlineData(4, 4)]
        [InlineData(5, 4)]
        [InlineData(6, 6)]
        [InlineData(7, 6)]
        [InlineData(8, 8)]
        [InlineData(11, 8)]
        [InlineData(12, 12)]
        [InlineData(13, 12)]
        [InlineData(15, 12)]
        [InlineData(16, 16)]
        [InlineData(64, 16)]
        public void CpuCoresBandIsTheLargestBandNotMoreThanTheCount(int count, int expected)
        {
            Assert.Equal(expected, DeviceDetails.CpuCoresBand(count));
        }

        [Theory]
        [InlineData(0.4, 0)] // Rounds to 0: not sent.
        [InlineData(0, 0)]
        [InlineData(-1, 0)]
        [InlineData(0.5, 1)]
        [InlineData(3, 1)]
        [InlineData(3.6, 4)]
        [InlineData(4, 4)]
        [InlineData(7.4, 4)]
        [InlineData(8, 8)]
        [InlineData(12, 12)]
        [InlineData(15.6, 16)]
        [InlineData(16, 16)]
        [InlineData(23, 16)]
        [InlineData(24, 24)]
        [InlineData(32, 32)]
        [InlineData(63, 32)]
        [InlineData(64, 64)]
        [InlineData(100, 64)]
        [InlineData(1e12, 64)]
        public void MemoryGbBandRoundsThenTakesTheLargestBandNotMoreThanIt(double gb, int expected)
        {
            Assert.Equal(expected, DeviceDetails.MemoryGbBand(gb));
        }

        [Theory]
        [InlineData(16384, 16)]
        [InlineData(16277, 16)] // Unity often reports a little less than the installed memory.
        [InlineData(8192, 8)]
        [InlineData(1536, 2)] // 1.5 rounds away from zero.
        [InlineData(1535, 1)]
        [InlineData(400, 0)] // Rounds to 0: not sent.
        [InlineData(0, 0)]
        [InlineData(-1, 0)]
        public void MemoryGbFromMbRounds(long megabytes, int expected)
        {
            Assert.Equal(expected, DeviceDetails.MemoryGbFromMb(megabytes));
        }

        [Fact]
        public void EveryEventHasScreenThenSystemAtTheEndOfTheContext()
        {
            foreach (var e in Events(new Device()))
            {
                var context = e.GetProperty("context");
                var keys = context.EnumerateObject().Select(p => p.Name).ToArray();
                Assert.Equal(new[] { "screen", "system" }, keys.Skip(keys.Length - 2));
                Assert.Equal("{\"width\":1920,\"height\":1080}", context.GetProperty("screen").GetRawText());
                Assert.Equal("{\"os_version\":\"11\",\"gpu\":\"NVIDIA GeForce RTX 3060\",\"cpu_cores\":12,\"memory_gb\":16}", context.GetProperty("system").GetRawText());
            }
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
            var details = new DeviceDetails { ScreenWidth = 0, ScreenHeight = -5, OsVersion = "  ", Gpu = "Null Device", CpuCores = 0, MemoryGb = 0 };
            foreach (var e in Events(new Device { DeviceDetails = details }))
            {
                Assert.False(e.GetProperty("context").TryGetProperty("screen", out _));
                Assert.False(e.GetProperty("context").TryGetProperty("system", out _));
            }
        }

        [Fact]
        public void TheSdkSendsBandsAndOnlyACoarseOsVersion()
        {
            var details = new DeviceDetails { ScreenWidth = 100001, ScreenHeight = 1080, OsVersion = "10.0.22631", CpuCores = 1025, MemoryGb = 23 };
            foreach (var e in Events(new Device { DeviceDetails = details }))
            {
                var context = e.GetProperty("context");
                Assert.Equal("{\"height\":1080}", context.GetProperty("screen").GetRawText());
                // A full build is not a coarse version: it is left out.
                Assert.Equal("{\"cpu_cores\":16,\"memory_gb\":16}", context.GetProperty("system").GetRawText());
            }
        }

        [Fact]
        public void TheSystemHasNoCpuName()
        {
            foreach (var e in Events(new Device()))
            {
                var system = e.GetProperty("context").GetProperty("system");
                Assert.Equal(new[] { "os_version", "gpu", "cpu_cores", "memory_gb" }, system.EnumerateObject().Select(p => p.Name).ToArray());
            }
        }

        [Fact]
        public void StringsAreTrimmedCutAndHaveNoControlCharacters()
        {
            var details = new DeviceDetails
            {
                OsVersion = " 14 ",
                Gpu = new string('x', 127) + "😀", // A surrogate pair across the limit is not split.
            };
            var system = Events(new Device { DeviceDetails = details })[0].GetProperty("context").GetProperty("system");
            Assert.Equal("14", system.Str("os_version"));
            Assert.Equal(new string('x', 127), system.Str("gpu"));
            details.Gpu = "\tAMD Radeon\nRX 7900 XTX  ";
            system = Events(new Device { DeviceDetails = details })[0].GetProperty("context").GetProperty("system");
            Assert.Equal("AMD Radeon RX 7900 XTX", system.Str("gpu"));
        }

        [Fact]
        public void TheDetailsAreReadOnceAtInit()
        {
            var device = new Device();
            var client = device.Launch();
            device.DeviceDetails.Gpu = "Changed";
            device.DeviceDetails.ScreenWidth = 800;
            client.Track("level_complete");
            client.RequestFlush();
            client.Update();
            Assert.All(device.Transport.AllEvents, e =>
            {
                Assert.Equal(1920, e.GetProperty("context").GetProperty("screen").GetProperty("width").GetInt32());
                Assert.Equal("NVIDIA GeForce RTX 3060", e.GetProperty("context").GetProperty("system").Str("gpu"));
            });
        }

        [Fact]
        public void BeforeSendSeesTheDetails()
        {
            object screen = null, system = null;
            var device = new Device();
            var client = device.Launch(Device.Options(o => o.BeforeSend = e =>
            {
                var context = (Dictionary<string, object>)e["context"];
                screen = context["screen"];
                system = context["system"];
                return e;
            }));
            client.Track("level_complete");
            var screenMap = Assert.IsType<Dictionary<string, object>>(screen);
            Assert.Equal(1920, screenMap["width"]);
            Assert.Equal(16, Assert.IsType<Dictionary<string, object>>(system)["memory_gb"]);
        }
    }
}
