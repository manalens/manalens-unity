using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ManalensSdk;
using Xunit;

namespace Manalens.Tests
{
    /// <summary>The Google Play install referrer (P-3032, sdks/SPEC.md "Android install referrer").</summary>
    public class InstallReferrerTests
    {
        const string Referrer = "utm_source=google-play&utm_medium=organic";

        static (Device device, FakeInstallReferrer play) AndroidDevice()
        {
            var play = new FakeInstallReferrer();
            return (new Device { InstallReferrer = play }, play);
        }

        static AnalyticsClient Launch(Device device, string storefront = "play", bool consentRequired = false) =>
            device.Launch(Device.Options(o => { o.Storefront = storefront; o.ConsentRequired = consentRequired; }), platform: "android");

        static List<JsonElement> Sent(Device device, AnalyticsClient client)
        {
            client.Update();
            client.SendNow();
            return device.Transport.AllEvents.Where(e => e.Name() == InstallReferrer.EventName).ToList();
        }

        static string Done(Device device) =>
            StateFile.TryParse(device.Storage.Blobs[AnalyticsClient.StateName], out var state) ? state.Get(InstallReferrer.StateKey) : null;

        [Fact]
        public void OkSendsOneEventWithTheReferrerAndNeverAsksAgain()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            Assert.Equal(1, play.Queries);
            play.Answer(InstallReferrer.Ok, Referrer, 1_799_999_000, 1_799_999_100);
            var events = Sent(device, client);
            var e = Assert.Single(events);
            Assert.Equal("{\"referrer\":\"utm_source=google-play&utm_medium=organic\",\"referrer_click_s\":1799999000,\"install_begin_s\":1799999100}", e.Props().GetRawText());
            Assert.Equal("sent", Done(device));
            client.BeginShutdown();

            var next = Launch(device);
            next.Update();
            Assert.Equal(1, play.Queries);
            Assert.Empty(Sent(device, next));
        }

        [Fact]
        public void ZeroTimestampsAndAnEmptyReferrerAreLeftOut()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            play.Answer(InstallReferrer.Ok, "  ", 0, -1);
            var e = Assert.Single(Sent(device, client));
            Assert.Equal("{}", e.Props().GetRawText());
            Assert.Equal("sent", Done(device));
        }

        [Fact]
        public void TheReferrerIsCleanedAndCutTo1024Characters()
        {
            var properties = InstallReferrer.Properties(new InstallReferrerResult { Referrer = "utm_source=a\nb" + new string('x', 2000), InstallBeginSeconds = 5 });
            Assert.Equal(1024, ((string)properties["referrer"]).Length);
            Assert.StartsWith("utm_source=a b", (string)properties["referrer"]);
            Assert.Equal(5L, properties["install_begin_s"]);
            Assert.False(properties.ContainsKey("referrer_click_s"));
        }

        [Theory]
        [InlineData(InstallReferrer.ServiceUnavailable)]
        [InlineData(InstallReferrer.ServiceDisconnected)]
        [InlineData(InstallReferrer.PermissionError)]
        [InlineData(42)]
        public void ATemporaryFailureAsksAgainAtTheNextLaunch(int code)
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            play.Answer(code);
            Assert.Empty(Sent(device, client));
            Assert.Equal("", Done(device));
            // Not again in the same launch.
            client.Update();
            Assert.Equal(1, play.Queries);

            var next = Launch(device);
            Assert.Equal(2, play.Queries);
            play.Answer(InstallReferrer.Ok, Referrer);
            Assert.Single(Sent(device, next));
        }

        [Fact]
        public void NoAnswerAsksAgainAtTheNextLaunch()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            Assert.Empty(Sent(device, client));
            Launch(device);
            Assert.Equal(2, play.Queries);
        }

        [Theory]
        [InlineData(InstallReferrer.FeatureNotSupported, "not_supported")]
        [InlineData(InstallReferrer.DeveloperError, "developer_error")]
        public void NotSupportedAndDeveloperErrorNeverAskAgain(int code, string done)
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            play.Answer(code);
            Assert.Empty(Sent(device, client));
            Assert.Equal(done, Done(device));
            Launch(device);
            Assert.Equal(1, play.Queries);
        }

        [Theory]
        [InlineData("android", "play", true)]
        [InlineData("android", "", true)]
        [InlineData("android", "steam", false)]
        [InlineData("android", "other", false)]
        [InlineData("windows", "play", false)]
        [InlineData("ios", "", false)]
        public void OnlyAndroidBuildsFromPlayAsk(string platform, string storefront, bool asks)
        {
            var play = new FakeInstallReferrer();
            var device = new Device { InstallReferrer = play };
            device.Launch(Device.Options(o => o.Storefront = storefront), platform: platform);
            Assert.Equal(asks ? 1 : 0, play.Queries);
            Assert.Equal(asks, InstallReferrer.ShouldAsk(platform, storefront, ""));
        }

        [Fact]
        public void NoQueryBeforeConsent()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device, consentRequired: true);
            client.Update();
            Assert.Equal(0, play.Queries);
            client.SetConsent(true);
            Assert.Equal(1, play.Queries);
            play.Answer(InstallReferrer.Ok, Referrer);
            Assert.Single(Sent(device, client));
        }

        [Fact]
        public void AnAnswerAfterAConsentWithdrawalIsDroppedAndAskedAgainLater()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            client.SetConsent(false);
            play.Answer(InstallReferrer.Ok, Referrer);
            client.Update();
            Assert.DoesNotContain(device.Transport.AllEvents, e => e.Name() == InstallReferrer.EventName);
            Assert.DoesNotContain(InstallReferrer.StateKey, device.Storage.Blobs[AnalyticsClient.StateName]);
            // Consent again in this launch: not asked again until the next launch.
            client.SetConsent(true);
            Assert.Equal(1, play.Queries);
            var next = Launch(device);
            Assert.Equal(2, play.Queries);
            play.Answer(InstallReferrer.Ok, Referrer);
            Assert.Single(Sent(device, next));
        }

        [Fact]
        public void AThrowingSourceLogsAndAsksAgainAtTheNextLaunch()
        {
            var (device, play) = AndroidDevice();
            play.Throw = true;
            var client = Launch(device);
            Assert.True(device.Log.Has("install referrer"));
            client.Track("level_complete");
            client.SendNow();
            Assert.Contains("level_complete", device.Transport.Names);
            play.Throw = false;
            Launch(device);
            Assert.Equal(2, play.Queries);
        }

        [Fact]
        public async Task TheAnswerMayComeFromAnotherThreadAndOnlyOnce()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            await Task.Run(() => play.Answer(InstallReferrer.Ok, Referrer));
            play.Answer(InstallReferrer.ServiceDisconnected); // Ignored: one answer per query.
            Assert.Single(Sent(device, client));
            Assert.Equal("sent", Done(device));
        }

        [Fact]
        public void TheEventIsOnDiskBeforeAnySend()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            device.Transport.Manual = true;
            play.Answer(InstallReferrer.Ok, Referrer);
            client.Update();
            Assert.Contains(InstallReferrer.EventName, device.Storage.Blobs[AnalyticsClient.QueueName]);
        }

        [Fact]
        public void AFailedQueueWriteKeepsAskingUntilTheEventIsOnDisk()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            device.Transport.Manual = true;
            device.Storage.FailWrites.Add(AnalyticsClient.QueueName);
            play.Answer(InstallReferrer.Ok, Referrer);
            client.Update();
            Assert.NotEqual("sent", Done(device));
            Assert.DoesNotContain(InstallReferrer.EventName, device.Storage.Blobs.GetValueOrDefault(AnalyticsClient.QueueName) ?? "");

            // The next save of the queue writes it, and only then the state.
            device.Storage.FailWrites.Remove(AnalyticsClient.QueueName);
            client.OnQuit();
            Assert.Contains(InstallReferrer.EventName, device.Storage.Blobs[AnalyticsClient.QueueName]);
            Assert.Equal("sent", Done(device));
        }

        [Fact]
        public void AQueueThatIsNeverWrittenAsksAgainAtTheNextLaunch()
        {
            var (device, play) = AndroidDevice();
            var client = Launch(device);
            device.Transport.Manual = true;
            device.Storage.FailWrites.Add(AnalyticsClient.QueueName);
            play.Answer(InstallReferrer.Ok, Referrer);
            client.Update();
            client.BeginShutdown();
            Assert.NotEqual("sent", Done(device));

            device.Storage.FailWrites.Remove(AnalyticsClient.QueueName);
            Launch(device).Update();
            Assert.Equal(2, play.Queries);
        }

        [Fact]
        public void BeforeSendSeesTheEvent()
        {
            var (device, play) = AndroidDevice();
            string seen = null;
            var client = device.Launch(Device.Options(o =>
            {
                o.Storefront = "play";
                o.BeforeSend = e =>
                {
                    if (e.TryGetValue("event", out var name) && (string)name == InstallReferrer.EventName) seen = (string)((Dictionary<string, object>)e["properties"])["referrer"];
                    return e;
                };
            }), platform: "android");
            play.Answer(InstallReferrer.Ok, Referrer);
            client.Update();
            Assert.Equal(Referrer, seen);
        }
    }
}
