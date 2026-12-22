# Manalens for Unity

Game analytics for Unity 2021.3 or later: sessions, launches, game events, errors and crashes. The SDK sends [app events](https://docs.manalens.dev/sdks/app-events) to `POST {endpoint}/v0/events` with your project's publishable key. It has no dependencies (on Android it uses the Google Play Install Referrer library, see [Android install referrer](#android-install-referrer)) and works on Windows, macOS, Linux, Android, iOS and WebGL.

Full guide: [docs.manalens.dev/sdks/unity](https://docs.manalens.dev/sdks/unity).

## Install

In Unity, open **Window > Package Manager**, click **+**, choose **Add package from git URL**, and paste:

```
https://github.com/manalens/manalens-unity.git#v0.15.0
```

Or add this line to `Packages/manifest.json` under `dependencies`:

```json
"dev.manalens.sdk": "https://github.com/manalens/manalens-unity.git#v0.15.0"
```

Keep the `#v0.15.0` tag, so your build does not change when we release a new version.

### From OpenUPM

The package is on [OpenUPM](https://openupm.com/packages/dev.manalens.sdk/). With the OpenUPM CLI, run this command in the project folder:

```
openupm add dev.manalens.sdk@0.15.0
```

## Start

```csharp
using System.Collections.Generic;
using UnityEngine;
using ManalensSdk;

public class Analytics : MonoBehaviour
{
    void Awake()
    {
        Manalens.Init(new ManalensOptions
        {
            PublishableKey = "YOUR_PUBLISHABLE_KEY",
            Endpoint = "https://YOUR_COLLECTOR_ENDPOINT",
            Build = "571",
            Storefront = "steam",
        });
    }
}

// Anywhere in your game:
Manalens.Track("level_complete", new Dictionary<string, object> { ["level"] = 3, ["score"] = 1200 });
Manalens.Identify("player_42");
Manalens.TrackError("Save failed", new TrackErrorOptions { ErrorType = "SaveFailed", Severity = "critical" });
```

The SDK sends `game_open`, `game_updated` (see [Updates](#updates)), `session_start`, `session_end`, captured exceptions and `game_crash` (after a crash; not on WebGL, where a closed tab has no quit event) for you.

**Crash stacks.** In Windows, macOS, and Linux players, `game_crash` also says where the game crashed. At the next launch, the SDK reads the crash data that Unity wrote: on Windows the newest crash folder (`%TEMP%\<company>\<product>\Crashes`, file `error.log`), else the previous Player log (`Player-prev.log` next to `Application.consoleLogPath`). It adds `stack` (managed C# frames first with Mono, then native frames; the top frames, at most 1024 characters), `error_type` (for example `SIGSEGV` or `EXCEPTION_ACCESS_VIOLATION`), `message`, `fingerprint`, `crash_source` (`unity_crash_folder` or `unity_player_log`), and `symbolicated`. The SDK installs no crash handler, reads at most 256 KB, never uploads `crash.dmp`, never sends the same file twice, and reads nothing before consent. Home folders and emails are removed. Set `CaptureCrashStacks = false` to turn it off.

**Hangs.** A watchdog thread checks a heartbeat that the main thread writes once per frame (`Update`). When one frame takes longer than `HangThresholdSeconds` (default `5`; other values than `0` are clamped to 1 to 60; also in **Project Settings > Manalens**), the main thread is stuck: the SDK sends an `error` with `error_type` `game_hang`, severity `error`, and `source` `auto`, once per stuck period. The watchdog writes the hang to disk (`manalens_hang.txt` in `Application.persistentDataPath`) while the game is stuck, so it is not lost when the player kills the game. Every hang has `handled` `false` and the message "The main thread was blocked for N s" (as the web SDK). When the game recovers, the hang is sent with `hang_duration_s` (seconds, one decimal, for example `6.2`), and N is that duration. When the game was killed while stuck, the next launch sends the hang in the old session, N is the threshold, and `game_crash` gets `hang_message_id` (the `message_id` of the last hang of that session). Unity cannot read the main thread stack from another thread, so a hang has no `stack`. `SetConsent(false)` and `Reset()` also clear the session and the breadcrumbs that the watchdog keeps, so no hang with old data is saved after them. No hang is counted while the game is unfocused or paused, while the editor is paused (each has its own flag), while a debugger is attached (a breakpoint), in the first 10 frames after `Init()`, on WebGL, or on a dedicated server build without `TrackServerBuilds`. Hangs use the same error limits as other automatic errors, and `BeforeSend` can drop them. Set `HangThresholdSeconds = 0` to turn it off.

**Steam Deck.** When the environment variable `SteamDeck` is `1` (Steam sets it on a Steam Deck), every event has `context.app.device` `steam_deck`. On other devices the SDK sends no `device` key. `context.app.platform` stays the OS: `linux` on SteamOS, or `windows` on a Deck with Windows. The SDK reads the variable once, in `Init()`.

**Storefront.** `context.app.storefront` is the `Storefront` option. Without it, when the SDK finds the Steam API (Steamworks.NET with a started Steam API, read with the store app ID below), the storefront is `steam`. A value that you set always wins.

**Store app ID (demo or full game).** Every event has `context.app.store_app_id`, the Steam App ID of the running build as text (for example `"1234560"`). A Steam demo has its own App ID, so Manalens can tell demo players from full game players. With Steamworks.NET (the define `MANALENS_STEAMWORKS_NET`, see [Verify Steam ownership](#verify-steam-ownership)) and a started Steam API, the SDK reads it with `SteamUtils.GetAppID()`: no code from your game. If your game calls `SteamAPI.Init()` after `Manalens.Init()`, the SDK reads again every 10 seconds, for about one minute; events before that have no key. The SDK reads only the App ID from Steam. To set it yourself, use `StoreAppId = "1234560"` in the options (or **Store App Id** in **Project Settings > Manalens**); your value wins. Only 1 to 10 digits are sent; another value is ignored with a warning. Without a value and without Steamworks.NET, there is no key.

**Device details.** Every event has `context.screen`, `context.system`, and `context.app.engine_version`, read once in `Init()` on the main thread. The values are the exact ones that Unity gives; Manalens derives bands and readable dimensions (for example resolution, GPU vendor, memory band) from them for filters and breakdowns, and keeps the exact values for SQL and crash triage.

- `screen.width`, `screen.height`: the primary screen size in pixels (`Screen.currentResolution`).
- `screen.dpi`: `Screen.dpi`, rounded to an integer.
- `screen.refresh_rate`: the refresh rate in Hz (`Screen.currentResolution.refreshRateRatio`; `refreshRate` before Unity 2022.2), with at most two decimals, for example `59.94`.
- `system.os_version`: the numeric OS version from `SystemInfo.operatingSystem`, without the OS name: `10.0.22631` on Windows (major.minor.build; Manalens shows a build of 22000 or more as Windows 11), `14.5.0` on macOS, the kernel version on Linux without its suffix (`6.5`), `14` on Android, `17.5.1` on iOS.
- `system.cpu`: the CPU model name (`SystemInfo.processorType`, at most 128 characters).
- `system.cpu_arch`: `x64`, `x86`, `arm64`, `arm`, or `other` (`RuntimeInformation.ProcessArchitecture`; `other` in a WebGL player).
- `system.cpu_cores`: the number of logical processors (`SystemInfo.processorCount`).
- `system.memory_mb`: physical memory in MB (`SystemInfo.systemMemorySize`).
- `system.gpu`: the GPU model name (`SystemInfo.graphicsDeviceName`, at most 128 characters). Not sent without graphics (`Null Device`).
- `system.vram_mb`: video memory in MB (`SystemInfo.graphicsMemorySize`).
- `system.graphics_api`: `SystemInfo.graphicsDeviceType` as `d3d11`, `d3d12`, `vulkan`, `metal`, `opengl` (OpenGL Core), `opengles`, `webgpu`, or `other`. A WebGL player sends `webgl2` (`webgl` for WebGL 1). Not sent without graphics.
- `system.device_model`: the device model on Android and iOS only (`SystemInfo.deviceModel`, for example `iPhone15,2` or `Pixel 8`). On desktop Unity gives board names, so it is not sent.
- `app.engine_version`: `Application.unityVersion`, for example `2022.3.18f1`.

Unity gives no GPU driver version, so the SDK sends no `system.gpu_driver`. A value that Unity does not give (an empty string, 0, a throw, a value outside the collector's range) is not sent, and an empty object is not sent. In text values, control characters become spaces, and the value is trimmed and cut to its length. `BeforeSend` sees the values but cannot change `screen`, `system`, or `app`. A custom engine layer gives `AppEnvironment.DeviceDetails` and `AppEnvironment.EngineVersion`.

Privacy: the values are device facts only. The SDK sends no serial numbers, no device or hardware IDs (`SystemInfo.deviceUniqueIdentifier` is not read), no IDFV or Android ID, no advertising IDs, and no MAC addresses, and Manalens never joins the values into an ID. The persistent anonymous ID of the install already identifies an install, so the exact hardware adds little. There is no option to turn the details off.

The `Basic` sample (Package Manager > Manalens > Samples) has a scene with buttons that send an event and an error.

## Updates

At launch, after `game_open`, the SDK sends `game_updated` when the app version (`AppVersion`, default `Application.version`) or `Build` is not the one of the last launch. It has `previous_version` and `previous_build`, the values of the last launch (an empty value is left out). The SDK saves the current values in its state file at each launch. It is never sent on the first open, before consent, in the Unity Editor, or on a dedicated server build without `TrackServerBuilds`. An editor run does not change the saved values. Like `game_open`, it is written to disk at once.

## Editor runs

Play mode in the Unity Editor sends events like a live game, and dev and live data go to the same project. Editor runs (`Application.isEditor`) send `EditorBuild` (default `"dev"`) as `context.app.build` in place of `Build`, so you can filter them out with no change to `Build`. Set `EditorBuild` (or **Editor Build** in **Project Settings > Manalens**) to another label, or to empty to send `Build`. A player build always sends `Build`. Editor runs send no `game_updated` and do not change the saved version. To send nothing from the editor, turn off **Enabled In Editor** (or pass `Enabled = !Application.isEditor`).

## Android install referrer

In Android players, the SDK asks Google Play once per install for the [install referrer](https://developer.android.com/google/play/installreferrer) and sends one `install_referrer` event with:

- `referrer`: the Play install referrer string (at most 1024 characters), for example `utm_source=google-play&utm_medium=organic`. Manalens reads `utm_source`, `utm_medium`, `utm_campaign`, `utm_term`, `utm_content`, and `gclid` from it.
- `referrer_click_s`: `referrerClickTimestampSeconds`, when it is not 0.
- `install_begin_s`: `installBeginTimestampSeconds`, when it is not 0.

The SDK asks at `Init()` (or at `SetConsent(true)` in consent mode; never before consent), only when `Storefront` is `play` or not set. The answer comes later; the event goes out when it arrives. After an answer `OK`, the SDK remembers in its state file that the event was sent. After `FEATURE_NOT_SUPPORTED` or `DEVELOPER_ERROR` it remembers to never ask again. After `SERVICE_UNAVAILABLE`, `SERVICE_DISCONNECTED`, another code, or no answer, it asks again at the next launch. No advertising ID, no extra permission, no prompt.

The SDK needs the Gradle dependency `com.android.installreferrer:installreferrer:2.2`:

- With the External Dependency Manager package (install it from Package Manager), nothing to do: the package declares it in `Editor/ManalensDependencies.xml`. Run **Assets > External Dependency Manager > Android Resolver > Resolve** if your project does not resolve on build.
- Without it, turn on **Player Settings > Android > Publishing Settings > Custom Main Gradle Template** and add the line to the `dependencies` block of `Assets/Plugins/Android/mainTemplate.gradle`:

  ```gradle
  implementation 'com.android.installreferrer:installreferrer:2.2'
  ```

- With **Minify** (R8 or ProGuard) on, keep the library's classes, which the SDK calls through JNI: add `-keep class com.android.installreferrer.** { *; }` to `Assets/Plugins/Android/proguard-user.txt` (**Custom Proguard File**).

Without the dependency, the SDK logs one warning per launch and sends no `install_referrer` event; everything else works. Any error of the Android call is logged once and does not stop the game. The Android code has not run on a device in this package's tests (the rules run in the .NET tests with a fake): check an internal test track build before you rely on it.

## Traits

`Manalens.Traits()` sets traits on this player. It needs no player ID: before `Identify()`, the traits belong to this install's anonymous ID; after it, to the player. A `null` value clears a trait.

```csharp
Manalens.Traits(new Dictionary<string, object> { ["level"] = 3, ["difficulty"] = "hard" });
```

- Values are strings, numbers, bools or `null`. At most 50 keys and 8 KB of JSON.
- The protected traits `email`, `itch_user_id`, `stripe_customer_id` and `paddle_customer_id` are not sent (one warning). Only a server with the secret key can set them.
- Like `Identify()`, it waits for consent. Calls before consent are merged and sent then.

## Cross-domain tracking

Open your website from the game: `GetCrossDomainUrl(url)` adds `mn_aid=<link code>`, a new random code. The first browser that opens the link joins this game install (two `alias` events), so reports count one player. Call it when the player clicks: calls in the same 60 seconds share one code.

```csharp
Application.OpenURL(Manalens.GetCrossDomainUrl("https://example.com/wiki"));
// https://example.com/wiki?mn_aid=<link code>
```

- The query and the fragment stay. A `mn_aid` that is already in the URL is replaced.
- Before consent, before `Init()`, or after `SetConsent(false)`, the URL is returned unchanged. After `Reset()`, the URL has the new anonymous ID.

## Verify Steam ownership

`Manalens.LinkSteam()` links the Steam account that runs the game to this install. Manalens checks a Steam ticket with Steam and reads which of your apps the account owns. The player does not sign in. See [Steam ownership](https://docs.manalens.dev/features/steam-ownership) and the [Link API](https://docs.manalens.dev/api/link).

- **Steamworks.NET:** set `SteamLink = true` in the options, or call `Manalens.LinkSteam()` after `SteamAPI.Init()`. The SDK calls `SteamUser.GetAuthTicketForWebApi("manalens")`, waits for `GetTicketForWebApiResponse_t`, and sends the ticket once per launch after consent. The helper compiles with the define `MANALENS_STEAMWORKS_NET`. The package sets it when the Steamworks.NET package (`com.rlabrecque.steamworks.net`) is installed. For a copy of Steamworks.NET in `Assets`, add the define in **Player Settings > Scripting Define Symbols**. Without it, the SDK has no Steam dependency.
- **Facepunch.Steamworks or your own Steam code:** make a ticket with the identity `manalens` and pass its bytes:

```csharp
var ticket = await SteamUser.GetAuthTicketForWebApiAsync("manalens"); // Facepunch.Steamworks
Manalens.LinkSteam(ticket.Data);
```

- `Manalens.SteamLinked += (linked, status, code) => ...` gives the answer. `code` is the API error code (for example `STEAM_TICKET_INVALID` or `STEAM_NOT_CONNECTED`), or `NETWORK_ERROR`, `CONSENT_REQUIRED` or `IDENTITY_CHANGED`.
- The request goes to `<ApiEndpoint>/v0/link`. `ApiEndpoint` defaults to the `Endpoint` with `events.` changed to `api.`.
- A refused ticket is not sent again. After a `429` with `Retry-After` (60 s or less), the SDK tries once more, but not after `SetConsent(false)` or `Reset()` during the wait.
- Say in your privacy notice that your game sends a Steam ticket to Manalens to confirm ownership.

## itch.io

The SDK can link the itch.io account of a player to this install. Add `scope = "profile:me"` to the launch action in the `.itch.toml` of your build:

```toml
[[actions]]
name = "play"
path = "<your executable>"
scope = "profile:me"
```

Manalens then marks itch.io buyers as owners, with no server code. Connect itch.io in Manalens first. See the [Link API](https://docs.manalens.dev/api/link#link-an-itchio-account).

- At game start, the itch.io app sets the environment variable `ITCHIO_API_KEY`. The option `ItchLink` is on by default. It sends this key to `<ApiEndpoint>/v0/link` once per launch.
- The SDK sends the key only after consent. It waits 20 seconds after the first accepted event batch, as the `SteamLink` option does. If you call `SetConsent(false)`, the SDK cancels a link that waits.
- The SDK reads the variable only in Windows, macOS, and Linux players. If the game does not start from the itch.io app, the variable is not set and the SDK sends nothing.
- To link at a different time, set `ItchLink = false` and call `Manalens.LinkItch()`. It reads the variable. `Manalens.LinkItch(key)` sends a key that you give.
- `Manalens.ItchLinked += (linked, status, code) => ...` gives the answer. `code` is the API error code (for example `ITCH_KEY_INVALID` or `ITCH_NOT_CONNECTED`), or `NETWORK_ERROR`, `CONSENT_REQUIRED`, or `IDENTITY_CHANGED`.
- A refused key is not sent again. If your project has no itch.io connection (`409 ITCH_NOT_CONNECTED`), the SDK stops for this launch and logs no warning.
- The SDK never logs or saves the key, and never puts it in an event or a trait.
- Tell players in your privacy notice that your game sends their itch.io key to Manalens to confirm ownership.

## No network

The SDK keeps events on disk and sends them in batches. When `Application.internetReachability` is `NotReachable`, the SDK starts no request: the events stay in the queue, and the wait after failed sends does not grow. When the device has a network again, the next tick (`FlushIntervalSeconds`) sends at once. Other `internetReachability` values do not prove a network, so a real network error still waits and tries again (2 s, 4 s, and so on, at most 300 s).

## BeforeSend

`BeforeSend` gets a copy of each event (track, identify, traits, error, automatic events) before it is queued. Return it (changed or not), or `null` to drop it. The SDK takes `event`, `properties`, `traits`, and `user_id` from the result. If the result changes or removes `type`, `message_id`, `anonymous_id`, `session_id`, or `context.app`, the SDK sends the original event.

```csharp
// Keep 10% of player_jump events (sampling).
var random = new System.Random();
Manalens.SetBeforeSend(e =>
    e.TryGetValue("event", out var name) && (string)name == "player_jump" && random.NextDouble() >= 0.1 ? null : e);

// Remove personal data from every event (PII scrub).
Manalens.SetBeforeSend(e =>
{
    ((Dictionary<string, object>)e["properties"]).Remove("email");
    if (e.TryGetValue("traits", out var traits)) ((Dictionary<string, object>)traits).Remove("email");
    return e;
});
```

## WebGL

A WebGL build runs in a browser, so its requests carry an `Origin` header. The collector accepts it when the page is on:

- your project domain or a subdomain (for example `play.example.com` for `example.com`);
- a host in **Project settings > Allowed origins**.

itch.io serves HTML5 builds from `html.itch.zone` and `html-classic.itch.zone`. A new project lists `*.itch.zone`, so an itch.io build works with no change. If you removed it, add `*.itch.zone` again (or click **Restore default**). For another portal, add its host (for example `*.crazygames.com`). A page on any other host gets 403. See [Allowed origins](https://docs.manalens.dev/sdks/app-events#allowed-origins).

## Layout

- `Runtime/Core`: the engine-independent SDK (no UnityEngine reference): envelopes, identity, sessions, queue, retries, consent, errors.
- `Runtime/Unity`: the Unity layer: the `Manalens` static API, a hidden MonoBehaviour (Update, focus, pause, quit, log capture), UnityWebRequest, and the WebGL storage (`localStorage` through `WebGL/ManalensStorage.jslib`, else PlayerPrefs). `AndroidInstallReferrer.cs` is the JNI glue for the Play install referrer.
- `Editor`: the **Project Settings > Manalens** page, and `ManalensDependencies.xml` (the Android dependency for the External Dependency Manager).
- `Samples~/Basic`: a bootstrap component.
- `Tests~`: .NET projects that build and test the core outside Unity (`dotnet test`), fixtures and a local end-to-end runner. Unity does not import folders that end in `~`.
- `.github/workflows`: CI (`ci.yml`) runs `dotnet test 'Tests~/Manalens.Core.Tests'`, the Unity layer compile check (`Tests~/UnityStubs`), and the `.meta` check on each pull request. `release.yml` makes a release from a `v*` tag.

To change the SDK, see [CONTRIBUTING.md](CONTRIBUTING.md): how to test, how to release, and the commit rules.

## Releases

Each [release](https://github.com/manalens/manalens-unity/releases) has `dev.manalens.sdk-<version>.tgz` (the package without `Tests~`, for **Add package from tarball**), `SHA256SUMS`, and the changes from `CHANGELOG.md`. GitHub Actions builds the tarball from the tagged commit and attests its build provenance. To check a download:

```bash
sha256sum --check --ignore-missing SHA256SUMS
gh attestation verify dev.manalens.sdk-<version>.tgz --repo manalens/manalens-unity
```

## License

MIT
