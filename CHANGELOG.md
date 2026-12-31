# Changelog

## 0.16.1 (2027-01-01)

- The SDK logs a warning when `Endpoint` or `ApiEndpoint` is an `http://` URL, because the data is then sent without encryption. The SDK still sends. A server on the same machine (`localhost`, `127.0.0.1`, `[::1]`) gives no warning.

## 0.16.0 (2026-12-25)

- Mobile games are not supported. Manalens is for games on PC, Mac, Linux, consoles, and the web, so the code for Android and iOS is removed:
  - The Google Play install referrer. The SDK sends no `install_referrer` event and no longer needs `com.android.installreferrer:installreferrer`. `Editor/ManalensDependencies.xml` is removed. If you added the Gradle line or the ProGuard rule by hand, you can remove them.
  - `context.system.device_model`, which only Android and iOS players sent.
  - For a custom engine layer: `AppEnvironment.InstallReferrer`, `IInstallReferrerSource`, `InstallReferrerResult`, `InstallReferrer`, and `DeviceDetails.DeviceModel` are removed.
- The platform values `android` and `ios` and the storefront value `play` are removed. The ingestion API does not accept them. A build for a platform that the SDK does not name, such as Android, sends `other`.
- Desktop and WebGL players send the same events as before.

## 0.15.0 (2026-12-22)

- Cross-domain links have a new code for each link: `GetCrossDomainUrl()` now puts a random link code (a UUID, version 8) in `mn_aid`, not the anonymous ID. The SDK sends one `alias` event with `link_id`, so Manalens knows that the code belongs to this game install. Only the first browser that opens a link joins the player, so a shared link no longer joins other players. The anonymous ID is no longer in the URL.
  - Calls in the same 60 seconds return the same code and send one event. Call the function when the player clicks.
  - When the event is not recorded (for example, `BeforeSend` drops it), the URL is returned unchanged.
  - Your website needs no change.
- Tests: the `GetCrossDomainUrl` tests check the code, the event, the reuse, `Reset()`, and `BeforeSend`.

## 0.14.0 (2026-12-05)

- itch.io link (P-2856): new option `ItchLink` (on by default), `Manalens.LinkItch(string key = null)`, and the event `ItchLinked`. If the launch action in `.itch.toml` has `scope = "profile:me"`, the itch.io app sets the environment variable `ITCHIO_API_KEY`. The SDK sends `{"provider":"itch","key":...,"anonymous_id":...}` to `/v0/link` on the API host, once per launch. It sends only after consent, and 20 seconds after the first accepted event batch, as the `SteamLink` option does. `SetConsent(false)` and `Reset()` cancel a link that waits. The SDK reads the variable only in Windows, macOS, and Linux players. A key that does not match `^[A-Za-z0-9._~+/=-]{16,2048}$` is not sent. The retry rules are the same as for Steam. A `409 ITCH_NOT_CONNECTED` stops the link for this launch with no warning. The SDK never logs or saves the key, and never puts it in an event or a trait. Steam and itch.io links share one request slot and go out one after the other. New for a custom engine layer and for tests: `AnalyticsClient.LinkItch()`, `AnalyticsClient.ItchLinked`, and `AnalyticsClient.ItchKeyVariable`.
- Tests: new `ItchLinkTests`.
- Unity Asset Store validator: the Basic sample scripts are now in the namespace `ManalensSdk.Samples`. The README and `Editor/ManalensDependencies.xml` call the Android resolver "the External Dependency Manager package". No change to the SDK code.

## 0.13.0 (2026-12-04)

- `game_updated` (P-2978): at launch, after `game_open`, the SDK sends `game_updated` when the saved app version or `Build` is not the current one. It has `previous_version` and `previous_build`, the values of the last launch; an empty value is left out, and with no saved value there is no event. It follows the rules of `game_open`: after consent, not on a dedicated server build without `TrackServerBuilds`, and written to disk at once. Never on the first open, and never in the Unity Editor. Then the SDK saves the current values in the state file (`app.app_version`, `app.build`). An editor run does not change the saved values. The first launch with this version saves the values and sends no `game_updated`.
- Editor build (P-2978): new option `EditorBuild` and **Editor Build** in **Project Settings > Manalens**, default `"dev"`. In the Unity Editor (`Application.isEditor`, new `AppEnvironment.IsEditor`), `context.app.build` is the editor build in place of `Build`, so you can filter editor runs out with no change to `Build`. An empty `EditorBuild` sends `Build`. A player build always sends `Build`. The same as **Editor Build** in the Unreal SDK. The `previous_build` of `game_crash` is the build that the crashed run sent. The Basic sample now sets `EditorBuild` (it used `Build = Application.isEditor ? editorBuild : build`).
- Storefront `steam` (P-2978): with no `Storefront` option, when the SDK finds the Steam API (Steamworks.NET with a started Steam API, where it reads the Steam App ID for `StoreAppId`), the storefront is `steam`. Steam is also read for this when `StoreAppId` is set. A value that you set always wins.
- Tests: new `GameUpdatedTests` and `EditorBuildTests`, and storefront tests in `InitTests`. The fixtures add `game_updated` to the second launch (`previous_version` `1.4.0`, `previous_build` `571`), after `game_open`, and the library version.

## 0.12.1 (2026-12-04)

- `context.screen.width` and `height` are now the primary screen (`Display.main.systemWidth` and `systemHeight`), as in the Godot and Unreal SDKs. Before, they were the screen with the game window (`Screen.currentResolution`). If Unity gives no primary size, the SDK uses `Screen.currentResolution`, as before. `dpi` and `refresh_rate` still come from the screen with the game window, which is the primary screen at start for most games.

## 0.12.0 (2026-12-03)

- Breaking: exact device details (P-3028). The SDK now sends the values that Unity gives, and the collector makes the bands and readable dimensions. `context.screen` has `width`, `height` (`Screen.currentResolution`), `dpi` (`Screen.dpi`, rounded to an integer), and `refresh_rate` (`Screen.currentResolution.refreshRateRatio`, or `refreshRate` before Unity 2022.2; at most two decimals). `context.system` has `os_version` (the numeric version from `SystemInfo.operatingSystem`: `10.0.22631` on Windows, `14.5.0` on macOS, the kernel version without its suffix on Linux, `14` on Android, `17.5.1` on iOS), `cpu` (`SystemInfo.processorType`), `cpu_arch` (`RuntimeInformation.ProcessArchitecture` as `x64`, `x86`, `arm64`, `arm`, or `other`; `other` in a WebGL player), `cpu_cores` (the exact `processorCount`), `memory_mb` (the exact `systemMemorySize`), `gpu` (`graphicsDeviceName`), `vram_mb` (`graphicsMemorySize`), `graphics_api` (`graphicsDeviceType` as `d3d11`, `d3d12`, `vulkan`, `metal`, `opengl`, `opengles`, `webgpu`, or `other`; `webgl2` in a WebGL 2 player and `webgl` in a WebGL 1 player; not sent for `Null`), and `device_model` (`SystemInfo.deviceModel`, on Android and iOS only). `context.app.engine_version` is `Application.unityVersion` (for example `2022.3.18f1`), sent when it is 1 to 32 characters of letters, digits, `.`, `_`, `+`, `-`, and space. `memory_gb` and the bands are gone. Unity gives no GPU driver version, so the SDK sends no `gpu_driver`. As before: the values are read once in `Init()` on the main thread; a value that Unity does not give or that is outside the collector's range is not sent; control characters become spaces and text is trimmed and cut to its length; an empty object is not sent; `BeforeSend` cannot change `screen`, `system`, or `app`. Still no serial numbers, no device or hardware IDs, no IDFV, no advertising IDs, and no MAC addresses. Removed: `DeviceDetails.MajorOsVersion()`, `CpuCoresBand()`, `MemoryGbBand()`, `MemoryGbFromMb()`, `CpuCoresBands`, `MemoryGbBands`, `ModelNameMaxLength`, and the field `DeviceDetails.MemoryGb`. New: the `DeviceDetails` fields `ScreenDpi`, `RefreshRate`, `Cpu`, `CpuArch`, `MemoryMb`, `GpuDriver`, `VramMb`, `GraphicsApi`, and `DeviceModel`; `DeviceDetails.CpuArchFromProcessArchitecture()`, `GraphicsApiFromUnity()`, and `EngineVersion()`; and `AppEnvironment.EngineVersion`. `DeviceDetails.OsVersionFromUnity()` now returns the full numeric version. Needs a collector that accepts the new keys.
- Android install referrer (P-3032): in Android players from Google Play (`Storefront` `play` or not set), the SDK asks the Play Install Referrer API once per launch, after consent, and sends one `install_referrer` event with `referrer` (at most 1024 characters), `referrer_click_s`, and `install_begin_s` (each left out when 0). After `OK`, the SDK saves in its state file that the event was sent, but only once the queue file with the event is written; while that write fails, it keeps the event in memory, tries the write again at each save, and asks again at the next launch if the write never worked. After `FEATURE_NOT_SUPPORTED` or `DEVELOPER_ERROR`, it saves that it must never ask again. After `SERVICE_UNAVAILABLE`, `SERVICE_DISCONNECTED`, another code, or no answer, it asks again at the next launch. No advertising ID, no extra permission, no prompt. The package declares the Gradle dependency `com.android.installreferrer:installreferrer:2.2` in `Editor/ManalensDependencies.xml` for the External Dependency Manager for Unity; without it, add the line to a custom main Gradle template (README). Without the dependency, the SDK logs one warning per launch and sends no event. The JNI glue (`AndroidInstallReferrer`, an `AndroidJavaProxy` for `InstallReferrerStateListener`) logs any error once and never stops the game. It has not run on a device in this package's tests; the rules run in the .NET tests with a fake. New for a custom engine layer and for tests: `IInstallReferrerSource`, `InstallReferrerResult`, `InstallReferrer`, and `AppEnvironment.InstallReferrer`.
- Tests: `DeviceDetailsTests` (the numeric OS version for Windows, macOS, Linux, Android, and iOS strings; the `cpu_arch` and `graphics_api` mappings; the engine version check; ranges; rounding; text cleaning; read once; `BeforeSend`) and `InstallReferrerTests` (each response code, no answer, a throw, storefronts and platforms, consent, an answer from another thread, the event on disk at once, a failed queue write). The fixtures get the full fixed set of the spec (also `gpu_driver` `560.94`, which Unity cannot read), `engine_version` `2022.3.18f1`, and the new library version.
- Breaking: cross-domain tracking has new names, as in other analytics SDKs (Segment `ajs_aid`, Immutable `imtbl_aid`). `Manalens.GetHandoffUrl(url)` is renamed `Manalens.GetCrossDomainUrl(url)` (and `AnalyticsClient.GetHandoffUrl` is renamed `AnalyticsClient.GetCrossDomainUrl`). The URL parameter is now `mn_aid=<anonymous id>`, without a timestamp (was `mana_handoff=<anonymous ID>.<unix seconds>`), so a link does not expire. A `mn_aid` that is already in the URL is replaced, and the value is URL-encoded. The query and the fragment stay. Before consent, without an anonymous ID, or after `SetConsent(false)`, the URL is returned unchanged, as before. `GetHandoffUrl` is removed, with no alias. The constant `AnalyticsClient.HandoffParam` is now `CrossDomainParam`. Use a web SDK that reads `mn_aid`.
- Tests: a plain URL, a URL with a query, with a fragment, an existing `mn_aid`, no timestamp, no consent, opt-out, and reset. The E2E result field `handoff_url` is now `cross_domain_url`.

## 0.11.0 (2026-11-29)

- Device details (P-2893): every event has `context.screen` (`width`, `height`: `Screen.currentResolution`) and `context.system` (`os_version`, `gpu`, `cpu_cores`, `memory_gb`). The values are coarse, so they cannot help to fingerprint a player. `os_version` is the major OS version only, from `SystemInfo.operatingSystem`: `11` or `10` on Windows (a build of 22000 or more is `11`), `14` on macOS (`10.15` for macOS 10), `6.5` on Linux (the kernel), the first number on other platforms. `gpu` is `graphicsDeviceName` (at most 128 characters). `cpu_cores` is the band of `processorCount` (`1`, `4`, `6`, `8`, `12`, or `16`), and `memory_gb` is the band of `systemMemorySize` rounded to GB (`1`, `4`, `8`, `12`, `16`, `24`, `32`, or `64`): the largest band that is not more than the value. No CPU name, no exact core count, no exact memory, no OS build, no serials, no device IDs, no driver versions. The SDK reads the values once, in `Init()` on the main thread. A value that Unity does not give (an empty string, 0, `Null Device`, a throw, memory that rounds to 0 GB, a version that does not match) is not sent, and an empty object is not sent. New for a custom engine layer and for tests: `DeviceDetails`, `DeviceDetails.OsVersionFromUnity()`, `DeviceDetails.MajorOsVersion()`, `DeviceDetails.CpuCoresBand()`, `DeviceDetails.MemoryGbBand()`, `DeviceDetails.MemoryGbFromMb()`, and `AppEnvironment.DeviceDetails`. Needs a collector that accepts `context.screen` and `context.system`.
- Tests: `DeviceDetailsTests` (the major OS version for Windows, macOS, Linux, Android, and iOS strings; both bands at their edges; memory rounding; no CPU name; left-out values; trim and cut; read once; BeforeSend). The fixtures get the fixed values of the spec (`screen` 1920x1080, an RTX 3060 system) and the new library version.

## 0.10.1 (2026-11-29)

- Smaller public API (P-2905): `AnalyticsClient.StoreAppId`, `AnalyticsClient.IsValidStoreAppId()`, the constants `StoreAppIdMaxLength`, `StoreAppIdReads`, and `StoreAppIdRetrySeconds`, and the hook `AppEnvironment.ReadStoreAppId` are now internal. Only the Unity layer and the tests use them. The option `ManalensOptions.StoreAppId` and **Store App Id** in **Project Settings > Manalens** do not change. The behavior does not change.
- Tests: the Unity layer compile check builds as the assembly `Manalens`, the name of `Runtime/Manalens.asmdef`, so it sees the same internals as Unity. The fixtures change only by the library version.

## 0.10.0 (2026-11-29)

- Store app ID (P-2905): every event has `context.app.store_app_id`, the Steam App ID of the running build as text (for example `"1234560"`). A Steam demo has its own App ID, so Manalens can tell the demo from the full game. With Steamworks.NET (`MANALENS_STEAMWORKS_NET`) and a started Steam API, the SDK reads it with `SteamUtils.GetAppID()`, with no code from the game. If the game starts Steam after `Init()`, the SDK reads again from `Update()` every 10 seconds, at most 6 reads in all (about one minute), as the `SteamLink` option does. It reads only the App ID from Steam. The new option `StoreAppId` (also in **Project Settings > Manalens**) sets the value by hand and wins over Steam. Only 1 to 10 digits are sent; another value is ignored with a warning. Without a value and without Steamworks.NET, the key is absent. New for a custom engine layer and for tests: `AppEnvironment.ReadStoreAppId`, `AnalyticsClient.StoreAppId`, and `AnalyticsClient.IsValidStoreAppId()`.
- Tests: the option, wrong values, the read from the store, the option wins, a store that starts later, the end of the reads, and a store value that is not digits. The fixtures change only by the library version.

## 0.9.0 (2026-11-28)

- Breaking: the game-to-website identity handoff has new names (P-2889). `Manalens.LinkUrl(url)` is now `Manalens.GetHandoffUrl(url)` (and `AnalyticsClient.LinkUrl` is now `AnalyticsClient.GetHandoffUrl`). The URL parameter `mana_hid` is now `mana_handoff`. `LinkUrl` is removed, with no alias. The behavior does not change: it makes a link to your website that keeps this player, with the value `<anonymous ID>.<unix seconds>`, and it returns the URL unchanged before consent or without an anonymous ID. The value holds the current time and the link works for 10 minutes, so call it when the player clicks. Use a web SDK that reads `mana_handoff`.

## 0.8.0 (2026-11-28)

- Steam Deck detection (P-2882): when the environment variable `SteamDeck` is `1` (Steam sets it on a Steam Deck), every event has `context.app.device` `steam_deck`. On other devices the key is not sent. `context.app.platform` does not change: it stays `linux` on SteamOS, or `windows` on a Deck with Windows. The SDK reads the variable once, in `Init()`. New: `Platforms.DetectDevice()` and `AppEnvironment.GetEnvironmentVariable` (default `System.Environment.GetEnvironmentVariable`) for a custom engine layer and for tests.

## 0.7.0 (2026-11-28)

- Breaking: the crash event is now `game_crash` (was `app_crash`), the hang `error_type` is now `game_hang` (was `app_hang`), and `hang_duration_ms` is now `hang_duration_s` in seconds (one decimal, for example `6.2`). The SDK does not send or accept the old names. Events that an older version queued on disk keep their old name.
- Hang detection (P-2833): a watchdog thread sends an `error` with `error_type` `game_hang` (severity `error`, `source` `auto`) when the main thread is stuck for longer than `HangThresholdSeconds` (new option and Project Settings field **Hang Threshold Seconds**, default `5`; `0` turns it off; other values are clamped to 1 to 60 s). Every hang has `handled` `false` and the message "The main thread was blocked for N s", the same text as the web SDK. The watchdog writes the hang to disk while the game is stuck, so a game that the player kills keeps it: the next launch sends it in the old session (N is the threshold), and `game_crash` gets the new property `hang_message_id`. A hang that ends is sent once, with `hang_duration_s` (seconds, one decimal; N is that duration). `SetConsent(false)` and `Reset()` also stop the count and clear the session and the breadcrumbs that the watchdog keeps. Focus loss and the editor's pause button pause the watchdog with separate flags (`HangWatchdog.PauseCause`), so one does not end the other. No stack: Unity cannot read the main thread stack from another thread. Not counted while the game is unfocused or paused, while the editor is paused, while a debugger is attached, in the first 10 frames after `Init()`, on WebGL, or on a quiet server build. The usual error limits and `BeforeSend` apply. New: `HangWatchdog`, `AppEnvironment.HangWatchdogThread`, `AnalyticsClient.CheckHang()`, `SetHangPaused()`, and `StopHangWatchdog()` for a custom engine layer.
- Tests: `HangTests`.

## 0.6.0 (2026-11-27)

- `SteamLink = true` now waits until the first event batch of the launch was accepted (a 2xx answer), plus 20 seconds, before it links the Steam account. Manalens merges the installs of one Steam account only when the install has its own events before a link. Before, on a first launch the link came before the first events were stored, so that install could not merge. A launch with no accepted batch (offline) makes no automatic link. `Manalens.LinkSteam()` from the game does not wait, as before; call it after your first events were sent if you link by hand. New: `AnalyticsClient.SteamLinkReady` and `SteamLinkDelaySeconds`.
## 0.5.1 (2026-11-27)

- Fix: a crash stack longer than 1024 characters made the collector refuse the whole `app_crash` (`INVALID_EVENT`), so the crash was lost. The stack now keeps the top frames, at most 1024 characters, the collector limit for a property value. Found in a production test of the Godot SDK, which had the same limit.

## 0.5.0 (2026-11-27)

- Crash stacks (P-2831): in Windows, macOS, and Linux players, `app_crash` now says where the game crashed. At the next launch, the SDK reads the crash data that Unity wrote for the crashed run (Windows: the newest crash folder's `error.log`; all desktop players: `Player-prev.log`) and adds `stack`, `error_type`, `message`, `fingerprint`, `crash_source`, and `symbolicated`. Mono players give the managed C# frames first. No crash handler; at most 256 KB read; `crash.dmp` is never sent; each file once; nothing before consent. New option `CaptureCrashStacks` (default `true`) and `AppEnvironment.CrashFiles` for a custom engine layer.

## 0.4.0 (2026-11-27)

- A `413` (batch too large) no longer drops the batch (P-2853). For a batch of more than 1 event, the SDK keeps the events and sends again at once with half the batch. It does not back off and does not count a failure. A `413` for 1 event drops that event and raises `SendFailed(413, 1)`, as the other refused `4xx`. After a `2xx`, batches use the normal size (`FlushAt`, at most 50) again.
- No send while the device has no network (P-2853). When `Application.internetReachability` is `NotReachable`, the SDK starts no request, keeps the events, and does not count a failure or back off. When the device has a network again, the next tick sends at once (before, a long time offline made the SDK wait up to 300 s). A real network error during a send still backs off. New `AnalyticsClient.IsOffline` (a `Func<bool>`) for a custom engine layer.

## 0.3.0 (2026-11-27)

- Breaking: standard names for error and crash events (the same in the Unity, Godot, and Unreal SDKs).
  - The crash event `app_unclean_exit` is now `app_crash`. Its properties (`previous_session_id`, `previous_build`, `previous_app_version`) and the rule that sends it do not change.
  - The `source` property of an `error` event is now `manual` (a `TrackError` call) or `auto` (any automatic capture). The old value `unity_log` is now `auto`. The engine is in `context.app.engine`.
  - `log_type` (`exception`, `error`, `assert`, `warning`) does not change. The per-session cap (`MaxAutoErrorsPerSession`) applies to `auto` errors only, as before.

## 0.2.0 (2026-11-27)

- New `Manalens.Traits(traits)` (P-2814): set traits on this player, with or without a player ID. Before `Identify()` the traits belong to the anonymous ID of this install. The protected traits `email`, `itch_user_id`, `stripe_customer_id`, and `paddle_customer_id` are not sent (one warning). Calls before consent are merged and sent after consent.
- New `Manalens.LinkSteam(byte[] ticket)`, `Manalens.LinkSteam()`, the option `SteamLink`, and the event `SteamLinked` (P-2815). The SDK posts a Steam Web API ticket (identity `manalens`) to `/v0/link` on the API host (new option `ApiEndpoint`; default: the `Endpoint` with `events.` changed to `api.`), after consent, from `Update()`. With Steamworks.NET (define `MANALENS_STEAMWORKS_NET`, set by the package's version define), the SDK asks Steam for the ticket itself. A refusal is not sent again; a `429` with `Retry-After` of 60 s or less is tried once more, but not after `SetConsent(false)` or `Reset()` during the wait.
- The WebGL and player transport now reads the response body of a `5xx` too, so the SDK can log its error code.
- The shared fixture scenario has a `traits` event.

## 0.1.6 (2026-11-26)

- Console values (P-2776). `context.app.platform` is now `ps5` (PS5), `xbox_series` (GameCoreXboxSeries), `xbox_one` (GameCoreXboxOne and the old XboxOne player), or `switch` (Switch) instead of `other`. New option `Platform`: empty (default) detects the platform; set it when the detection cannot name the console, for example `"switch2"` in a Nintendo Switch 2 build. `Storefront` also accepts `psn`, `xbox`, and `nintendo`.

## 0.1.5 (2026-11-26)

- Dedicated server builds (G-2533): a player built with the `UNITY_SERVER` define, or a player started with `-batchmode`, sends no `game_open`, `session_start`, `session_end`, or `app_unclean_exit`, and does not count as an install. The SDK logs one line that says why. `Track()` and `Identify()` still work. The Unity Editor is never a server build, also in batch mode (test runs, builds), so Play mode and **Send test event** do not change. The new option `TrackServerBuilds` (default `false`, also on the settings asset) sends the automatic events from a server build. New `AppEnvironment.IsServerBuild` for a custom engine layer. See the new docs page "Multiplayer and dedicated servers".

## 0.1.4 (2026-11-26)

- Each request sends `sent_at`, the device clock at the time of the send. The collector uses it to correct the event times, so a device clock that is fast or slow no longer gives wrong times or refused events (P-2799).
- The SDK follows `Retry-After` (P-2794). After a retried response (network error, `408`, `429`, `5xx`), it waits at least the `Retry-After` value (seconds or an HTTP date), at most 1 hour. Without the header, the backoff stays as before (2, 4, 8 ... seconds with jitter, at most 5 minutes). The collector sends `Retry-After` with a rate limit `429` and with a `503`, so the SDK no longer retries before the collector is ready.
- New optional interface `IRetryAfterTransport` (extends `ITransport`): a `Send` overload whose callback also gives the raw `Retry-After` header. The built-in `UnityWebRequest` transport implements it. This change is backward compatible: `ITransport` does not change, and a custom transport that implements only `ITransport` still compiles and works, with the backoff only. To follow `Retry-After` with a custom transport, implement `IRetryAfterTransport` too.
- New `AnalyticsClient.ParseRetryAfter(header, nowUnixSeconds)` and `AnalyticsClient.MaxRetryAfterSeconds` (3600).
- Changed: `BeforeSend` and `SetBeforeSend()` now run on every event (track, identify, error, and the automatic events), not only on errors. The callback gets a copy of the whole event (`type`, `event`, `properties`, `traits`, `user_id`, ...) instead of the error properties; return it (changed or not), or `null` to drop it. The SDK takes `event`, `properties`, `traits`, and `user_id` from the result. If the result changes or removes `type`, `message_id`, `anonymous_id`, `session_id`, or `context.app`, the original event is sent. Errors pass the error limits first. A callback that throws drops the event. Update a callback that read `props["message"]` to read the `properties` of the event (G-2527).
- Privacy: `SetConsent(false)` and `Reset()` now clear the breadcrumbs (the last event names), the error limits, and the dropped-error count. Event names from before a withdrawal or a sign-out no longer reach a later `error` event. `Reset()` sends the old `errors_dropped` in the old `session_end` first. `SetConsent(false)` also drops the log messages that wait for the next `Update()` (P-2783).
- Privacy: errors captured from `Application.logMessageReceived` are cleaned before they are queued, with the rules of the Unreal plugin. The home folder and `/Users/<name>`, `/home/<name>`, `X:\Users\<name>` become `~`. URLs lose their user, query, and fragment. Emails become `[email]`. The values after `key`, `token`, `secret`, `password`, and `authorization` with `=` or `:` (also JSON, and quoted values up to the closing quote) and after `bearer`, JWTs, base64 runs of 24 or more characters with `+` or a trailing `=`, and runs of 24 or more letters, digits, `_`, and `-` become `[redacted]`. The exception type at the start of a message is kept. The fingerprint is computed from the cleaned text. `TrackError()` text is not changed (P-2783).

## 0.1.3 (2026-11-26)

- Setup without code (G-2532): **Project Settings > Manalens** (also **Tools > Manalens > Settings**) creates `Assets/Resources/ManalensSettings.asset`. With a key and AutoInitialize on, the SDK starts by itself after the first scene loads. `Manalens.Init(options)` called in `Awake` wins. `Manalens.Init()` with no options uses the asset.
- The settings page checks the key and has **Send test event** (one `manalens_test_event` with build `editor`, straight to the collector, no install and no session) with the result and the collector's reason. In Play mode it shows tracking on or off, the anonymous and session IDs, the queue, the last send result and the recent events, with **Flush now**. The page is in an editor-only assembly (`Manalens.Editor`), not in player builds.
- New read-only properties: `Manalens.IsTracking`, `Manalens.LastSendResult` and `Manalens.RecentEvents` (the last 20 queued events as JSON; cleared by `SetConsent(false)`).

## 0.1.2 (2026-11-26)

- Fixed: a focus event after `Shutdown()` started a new, empty session. Now a focus event keeps only an open session alive; the next event starts a new one. Unity sends `OnApplicationFocus` on the first frames, so a game that calls `Shutdown()` early (for example the `with-unity` demo) sent one extra `session_start`. Same rule as the flush timer in 0.1.1.

## 0.1.1 (2026-11-26)

- Fixed: a quit added an empty session. While `Shutdown()` waited for the last send, the flush timer could fire and start a new session after `session_end`. So each quit counted one extra session with no events. Found in the `with-unity` example run (P-2676).
- Fixed: an install could be lost. `game_open` (with `is_first_open`) and `app_unclean_exit` stayed only in memory until the next save of the queue (a full batch, the flush timer, focus loss, or quit). A first launch with no network that was killed before then lost the install, and the next launch sent `is_first_open` false. Now the queue is written to disk as soon as these events are queued, before any send (P-2773).

Fixes from the first test in a real Unity Editor and real players (Unity 6.6: Play mode, a macOS Mono player, a WebGL IL2CPP build):

- WebGL: no `app_unclean_exit` after a closed or reloaded tab. A tab has no quit event, so every reload was reported as a crash.
- Errors of the Unity Editor itself (for example the search index) are no longer sent from Play mode.
- Release players: the module ID in a stack frame (`(at <b67c...>:0)`) is no longer used as the file. It changes with each build, so the same error got a new fingerprint in each build.
- The `Basic` sample has a scene (`Basic.unity`) with a demo panel.
- Refused events of an accepted batch (`202` with `rejected` above 0, P-2787) are dropped, logged with their reason codes, and reported by `SendFailed(202, count)`. `Flushed` counts only the stored events.
- WebGL: the state and the queue are in the browser's `localStorage`, written at once (a `.jslib` plugin). With PlayerPrefs, a reload right after the first launch lost the state and made a new anonymous ID (10 of 10 tries in a test), so one player counted as two. An opt-out followed by an immediate reload was lost in the same way (5 of 5 tries), and tracking started again (P-2791). A state that 0.1.0 kept in PlayerPrefs moves to `localStorage` on the first read. Without `localStorage` (some private modes and sandboxed iframes), the SDK uses PlayerPrefs.

## 0.1.0 (2026-11-24)

First version. Same behavior and wire format as the Godot SDK 0.1.0:

- `Init`, `Track`, `Identify`, `Reset`, `SetConsent`, `Flush`, `Shutdown`, `LinkUrl`, `SetEndpoint`.
- Persistent anonymous ID, sessions that rotate after 30 minutes without focus or events and when they are 24 hours old (a game that stays open gets a `session_end` and a `session_start` every 24 hours), automatic `game_open`, `session_start` and `session_end`.
- A refused batch is dropped and never sent again. The warning in the log has the reason of the collector, for example `SESSION_ID_REQUIRED`. `ITransport.Send` gives the response body to its callback for this.
- Offline queue on disk (PlayerPrefs on WebGL), batches of up to 50, retries with backoff and jitter, a 7-day limit.
- `TrackError` and automatic capture of exceptions, `Debug.LogError` and failed asserts. `app_unclean_exit` after a crash.
- `Enabled` option (keep editor runs out of reports), `Flushed` and `SendFailed` events.
- Refuses secret keys and API keys.
- Consent fails closed: an opt-out marker file, atomic writes, and an unreadable or damaged state keeps the SDK off.
