using System.Collections.Generic;
using System.Linq;
using ManalensSdk;
using Xunit;

namespace Manalens.Tests
{
    /// <summary>LinkItch() and the ItchLink option (P-2856) with a mocked transport.</summary>
    public class ItchLinkTests
    {
        const string Key = "eyJhbGciOiJIUzI1NiJ9.eyJzY29wZXMiOlsicHJvZmlsZTptZSJdfQ.c2lnbmF0dXJlX2hlcmU-_~+/=";

        static List<Request> Links(Device device) => device.Transport.Requests.Where(r => r.Url.EndsWith("/v0/link")).ToList();

        /// <summary>A launch with ITCHIO_API_KEY set (or not), the first batch sent and accepted.</summary>
        static (Device device, AnalyticsClient client, List<(bool, int, string)> results) Launch(string key = Key, string platform = "windows", System.Action<ManalensOptions> change = null)
        {
            var device = new Device();
            if (key != null) device.EnvironmentVariables[AnalyticsClient.ItchKeyVariable] = key;
            var client = device.Launch(Device.Options(o => { o.FlushAt = 50; change?.Invoke(o); }), platform: platform);
            var results = new List<(bool, int, string)>();
            client.ItchLinked += (linked, status, code) => results.Add((linked, status, code));
            client.Update(); // Sends game_open and session_start: the first accepted batch.
            return (device, client, results);
        }

        static void Wait(Device device, AnalyticsClient client)
        {
            device.Clock.Advance(AnalyticsClient.SteamLinkDelaySeconds);
            client.Update();
        }

        [Fact]
        public void TheItchLinkOptionIsOnByDefault()
        {
            Assert.True(new ManalensOptions().ItchLink);
        }

        [Fact]
        public void SendsTheKeyWithProviderItchOncePerLaunch()
        {
            var (device, client, results) = Launch(change: o => o.Endpoint = "https://events.manalens.dev");
            Assert.Empty(Links(device));
            device.Clock.Advance(AnalyticsClient.SteamLinkDelaySeconds - 1);
            client.Update();
            Assert.Empty(Links(device)); // Waits 20 s after the first accepted batch, as the SteamLink option.
            Wait(device, client);
            var links = Links(device);
            Assert.Single(links);
            Assert.Equal("https://api.manalens.dev/v0/link", links[0].Url);
            Assert.Equal(Device.Key, links[0].Headers["x-publishable-key"]);
            Assert.Equal("{\"provider\":\"itch\",\"key\":\"" + Key + "\",\"anonymous_id\":\"" + client.AnonymousId + "\"}", links[0].Body);
            Assert.Equal(new[] { (true, 202, "") }, results);
            for (var i = 0; i < 3; i++) { device.Clock.Advance(120); client.Update(); }
            Assert.Single(Links(device));
        }

        [Fact]
        public void NotSentBeforeConsentAndSentAfterConsent()
        {
            var (device, client, results) = Launch(change: o => o.ConsentRequired = true);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Empty(device.Transport.Requests);
            client.SetConsent(true);
            client.Update(); // The first accepted batch.
            Assert.Empty(Links(device));
            Wait(device, client);
            Assert.Single(Links(device));
            Assert.Equal(new[] { (true, 202, "") }, results);
        }

        [Fact]
        public void RevokingConsentCancelsAPendingLink()
        {
            var (device, client, results) = Launch(key: null);
            Assert.True(client.LinkItch(Key));
            Assert.True(client.IsLinking);
            client.SetConsent(false);
            Assert.False(client.IsLinking);
            client.SetConsent(true);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Empty(Links(device));
            Assert.Empty(results);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("tooshort")]
        [InlineData("has spaces in the key, not valid")]
        [InlineData("key\"with\"quotes0123456789")]
        public void NotSentWithNoKeyOrAnInvalidKey(string key)
        {
            var (device, client, results) = Launch(key: key);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Empty(Links(device));
            Assert.Empty(results);
            Assert.False(client.LinkItch());
        }

        [Fact]
        public void AKeyOver2048CharactersIsNotSent()
        {
            var (device, client, _) = Launch(key: new string('a', 2049));
            Wait(device, client);
            Assert.Empty(Links(device));
        }

        [Theory]
        [InlineData("web")]
        [InlineData("android")]
        [InlineData("ios")]
        [InlineData("ps5")]
        [InlineData("switch")]
        [InlineData("other")]
        public void NotReadOutsideDesktopPlayers(string platform)
        {
            var (device, client, _) = Launch(platform: platform);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Empty(Links(device));
            Assert.False(client.LinkItch());
        }

        [Theory]
        [InlineData("macos")]
        [InlineData("linux")]
        public void ReadOnMacOsAndLinux(string platform)
        {
            var (device, client, _) = Launch(platform: platform);
            Wait(device, client);
            Assert.Single(Links(device));
        }

        [Fact]
        public void TheOptionOffSendsNothing()
        {
            var (device, client, _) = Launch(change: o => o.ItchLink = false);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Empty(Links(device));
        }

        [Fact]
        public void NotConnectedStopsWithNoRetryAndNoWarning()
        {
            var (device, client, results) = Launch();
            device.Transport.Statuses.Enqueue(409);
            device.Transport.ResponseBody = "{\"error\":{\"code\":\"ITCH_NOT_CONNECTED\",\"message\":\"no\"}}";
            Wait(device, client);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Single(Links(device));
            Assert.Equal(new[] { (false, 409, "ITCH_NOT_CONNECTED") }, results);
            Assert.DoesNotContain(device.Log.Lines, line => line.StartsWith("warning:") && line.Contains("LinkItch"));
        }

        [Fact]
        public void AnInvalidKeyIsNotSentAgain()
        {
            var (device, client, results) = Launch();
            device.Transport.Statuses.Enqueue(400);
            device.Transport.ResponseBody = "{\"error\":{\"code\":\"ITCH_KEY_INVALID\",\"message\":\"no\"}}";
            Wait(device, client);
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Single(Links(device));
            Assert.Equal(new[] { (false, 400, "ITCH_KEY_INVALID") }, results);
        }

        [Fact]
        public void TriesOnceMoreAfterA429WithRetryAfter()
        {
            var (device, client, results) = Launch();
            device.Transport.Statuses.Enqueue(429);
            device.Transport.RetryAfter = "2";
            Wait(device, client);
            Assert.Single(Links(device));
            device.Clock.Advance(2.5);
            client.Update();
            Assert.Equal(2, Links(device).Count);
            Assert.Equal(Links(device)[0].Body, Links(device)[1].Body);
            Assert.Equal(new[] { (true, 202, "") }, results);
        }

        [Fact]
        public void TheKeyIsNeverInAnEventOrALogLine()
        {
            var (device, client, _) = Launch(change: o => o.Debug = true);
            client.Track("level_start", new Dictionary<string, object> { ["level"] = 1 });
            Wait(device, client);
            client.Track("level_end");
            client.Traits(new Dictionary<string, object> { ["mode"] = "hard" });
            client.SendNow();
            Assert.Single(Links(device));
            var events = device.Transport.Requests.Where(r => r.Url.EndsWith("/v0/events")).ToList();
            Assert.NotEmpty(events);
            Assert.DoesNotContain(events, r => r.Body.Contains("eyJhbGciOiJIUzI1NiJ9"));
            Assert.DoesNotContain(client.RecentEvents, e => e.Contains("eyJhbGciOiJIUzI1NiJ9"));
            Assert.DoesNotContain(device.Log.Lines, line => line.Contains("eyJhbGciOiJIUzI1NiJ9"));
            Assert.DoesNotContain(device.Storage.Blobs.Values, text => text.Contains("eyJhbGciOiJIUzI1NiJ9"));
        }

        [Fact]
        public void LinkItchWithAKeyDoesNotWaitAndStopsTheAutomaticLink()
        {
            var (device, client, results) = Launch();
            Assert.True(client.LinkItch(Key));
            client.Update();
            Assert.Single(Links(device));
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Single(Links(device));
            Assert.Equal(new[] { (true, 202, "") }, results);
        }

        [Fact]
        public void LinkItchWithNoKeyReadsTheEnvironmentVariable()
        {
            var (device, client, _) = Launch();
            Assert.True(client.LinkItch());
            client.Update();
            Assert.Single(Links(device));
            Assert.Contains("\"provider\":\"itch\"", Links(device)[0].Body);
        }

        [Fact]
        public void SteamAndItchLinksGoOutOneAfterTheOther()
        {
            var (device, client, results) = Launch();
            var steam = new List<(bool, int, string)>();
            client.SteamLinked += (linked, status, code) => steam.Add((linked, status, code));
            client.LinkSteam(new byte[] { 20, 0, 0, 0, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21 });
            client.LinkItch(Key);
            client.Update();
            client.Update();
            var links = Links(device);
            Assert.Equal(2, links.Count);
            Assert.Contains("\"provider\":\"steam\"", links[0].Body);
            Assert.Contains("\"provider\":\"itch\"", links[1].Body);
            Assert.Equal(new[] { (true, 202, "") }, steam);
            Assert.Equal(new[] { (true, 202, "") }, results);
        }

        [Fact]
        public void DoesNothingWhenDisabled()
        {
            var (device, client, results) = Launch(change: o => o.Enabled = false);
            Assert.False(client.LinkItch(Key));
            for (var i = 0; i < 3; i++) Wait(device, client);
            Assert.Empty(device.Transport.Requests);
            Assert.Empty(results);
        }
    }
}
