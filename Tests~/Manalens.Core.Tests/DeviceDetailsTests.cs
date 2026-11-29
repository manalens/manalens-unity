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
        [InlineData("Windows 11  (10.0.22631) 64bit", "10.0.22631")]
        [InlineData("Windows 10  (10.0.19045) 64bit", "10.0.19045")]
        [InlineData("Windows 7 Service Pack 1 (6.1.7601) 64bit", "6.1.7601")]
        [InlineData("Mac OS X 14.5.0", "14.5.0")]
        [InlineData("Mac OS X 10.15.7", "10.15.7")]
        [InlineData("macOS 15.1", "15.1")]
        [InlineData("Linux 6.5 Ubuntu 22.04 64bit", "6.5")]
        [InlineData("Linux 6.1 SteamOS 3.6.19 64bit", "6.1")]
        [InlineData("Ubuntu 22.04.4 LTS", "22.04.4")]
        [InlineData("Android OS 14 / API-34 (UP1A.231005.007/10754064)", "14")]
        [InlineData("Android OS 9 / API-28 (PPR1.180610.011/G960FXXU7DTAA)", "9")]
        [InlineData("iOS 17.5.1", "17.5.1")]
        [InlineData("iPadOS 17.5", "17.5")]
        [InlineData("Linux 64bit", null)]
        [InlineData("Unknown", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void OsVersionFromUnityKeepsOnlyTheVersion(string operatingSystem, string expected)
        {
            Assert.Equal(expected, DeviceDetails.OsVersionFromUnity(operatingSystem));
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
                Assert.Equal("{\"os_version\":\"10.0.22631\",\"gpu\":\"NVIDIA GeForce RTX 3060\",\"cpu\":\"AMD Ryzen 5 5600X 6-Core Processor\",\"cpu_cores\":12,\"memory_gb\":16}", context.GetProperty("system").GetRawText());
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
            var details = new DeviceDetails { ScreenWidth = 0, ScreenHeight = -5, OsVersion = "  ", Gpu = "Null Device", Cpu = "", CpuCores = 0, MemoryGb = 0 };
            foreach (var e in Events(new Device { DeviceDetails = details }))
            {
                Assert.False(e.GetProperty("context").TryGetProperty("screen", out _));
                Assert.False(e.GetProperty("context").TryGetProperty("system", out _));
            }
        }

        [Fact]
        public void OutOfRangeNumbersAreLeftOut()
        {
            var details = new DeviceDetails { ScreenWidth = 100001, ScreenHeight = 1080, CpuCores = 1025, MemoryGb = 65537, Cpu = "Apple M2" };
            foreach (var e in Events(new Device { DeviceDetails = details }))
            {
                var context = e.GetProperty("context");
                Assert.Equal("{\"height\":1080}", context.GetProperty("screen").GetRawText());
                Assert.Equal("{\"cpu\":\"Apple M2\"}", context.GetProperty("system").GetRawText());
            }
        }

        [Fact]
        public void StringsAreTrimmedCutAndHaveNoControlCharacters()
        {
            var details = new DeviceDetails
            {
                OsVersion = " " + new string('1', 70) + " ",
                Gpu = "\tAMD Radeon\nRX 7900 XTX  ",
                Cpu = new string('x', 127) + "😀", // A surrogate pair across the limit is not split.
            };
            var system = Events(new Device { DeviceDetails = details })[0].GetProperty("context").GetProperty("system");
            Assert.Equal(new string('1', 64), system.Str("os_version"));
            Assert.Equal("AMD Radeon RX 7900 XTX", system.Str("gpu"));
            Assert.Equal(new string('x', 127), system.Str("cpu"));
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
