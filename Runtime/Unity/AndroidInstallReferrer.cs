using System;
using System.Threading;
using UnityEngine;
using UnityEngine.Scripting;

namespace ManalensSdk
{
    /// <summary>
    /// The Google Play Install Referrer API (P-3032) through JNI:
    /// InstallReferrerClient.newBuilder(context).build().startConnection(listener),
    /// with an AndroidJavaProxy for InstallReferrerStateListener. Needs the
    /// Gradle dependency com.android.installreferrer:installreferrer:2.2
    /// (Editor/ManalensDependencies.xml for the External Dependency Manager,
    /// or the README). The rules (when to ask, what to remember, the event)
    /// are in the core (InstallReferrer, AnalyticsClient). This glue only
    /// reads the answer: any exception is logged once and counts as no
    /// answer, so the SDK asks again at the next launch. Not run on a device
    /// by the package tests.
    /// </summary>
    internal sealed class AndroidInstallReferrer : IInstallReferrerSource
    {
        const string ClientClass = "com.android.installreferrer.api.InstallReferrerClient";
        const string ListenerInterface = "com.android.installreferrer.api.InstallReferrerStateListener";

        // Kept until the answer, so the garbage collector does not release the client or the listener early.
        static AndroidJavaObject _client;
        static Listener _listener;
        static int _warned;
        readonly ILog _log;

        AndroidInstallReferrer(ILog log)
        {
            _log = log;
        }

        /// <summary>The source for this player: Android players only, else null.</summary>
        public static IInstallReferrerSource ForThisPlayer(ILog log) =>
            Application.platform == RuntimePlatform.Android ? new AndroidInstallReferrer(log) : null;

        public void Query(Action<InstallReferrerResult> done)
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                using (var clientClass = new AndroidJavaClass(ClientClass))
                using (var builder = clientClass.CallStatic<AndroidJavaObject>("newBuilder", context))
                {
                    var client = builder.Call<AndroidJavaObject>("build");
                    var listener = new Listener(client, done, this);
                    _client = client;
                    _listener = listener;
                    client.Call("startConnection", listener);
                }
            }
            catch (Exception e)
            {
                // Most likely the Gradle dependency is missing (ClassNotFoundException).
                Warn("could not ask Google Play for the install referrer. Add com.android.installreferrer:installreferrer:2.2 to the Gradle dependencies (see the README). " + e.Message);
                Release();
            }
        }

        void Warn(string message)
        {
            if (Interlocked.Exchange(ref _warned, 1) == 0) _log?.Warning(message);
        }

        static void Release()
        {
            var client = _client;
            _client = null;
            _listener = null;
            if (client == null) return;
            try { client.Call("endConnection"); } catch (Exception) { }
            try { client.Dispose(); } catch (Exception) { }
        }

        /// <summary>InstallReferrerStateListener. Java calls it on its own thread.</summary>
        sealed class Listener : AndroidJavaProxy
        {
            readonly AndroidJavaObject _client;
            readonly Action<InstallReferrerResult> _done;
            readonly AndroidInstallReferrer _owner;
            int _answered;

            public Listener(AndroidJavaObject client, Action<InstallReferrerResult> done, AndroidInstallReferrer owner) : base(ListenerInterface)
            {
                _client = client;
                _done = done;
                _owner = owner;
            }

            [Preserve]
            public void onInstallReferrerSetupFinished(int responseCode)
            {
                if (Interlocked.Exchange(ref _answered, 1) != 0) return;
                var result = new InstallReferrerResult { ResponseCode = responseCode };
                try
                {
                    if (responseCode == InstallReferrer.Ok)
                    {
                        using (var details = _client.Call<AndroidJavaObject>("getInstallReferrer"))
                        {
                            result.Referrer = details.Call<string>("getInstallReferrer");
                            result.ReferrerClickSeconds = details.Call<long>("getReferrerClickTimestampSeconds");
                            result.InstallBeginSeconds = details.Call<long>("getInstallBeginTimestampSeconds");
                        }
                    }
                }
                catch (Exception e)
                {
                    // getInstallReferrer can throw a RemoteException: ask again at the next launch.
                    _owner.Warn("could not read the install referrer: " + e.Message);
                    result = new InstallReferrerResult { ResponseCode = InstallReferrer.ServiceUnavailable };
                }
                Finish(result);
            }

            [Preserve]
            public void onInstallReferrerServiceDisconnected()
            {
                // Only before an answer counts: the SDK asks again at the next launch, not now.
                if (Interlocked.Exchange(ref _answered, 1) != 0) return;
                Finish(new InstallReferrerResult { ResponseCode = InstallReferrer.ServiceDisconnected });
            }

            void Finish(InstallReferrerResult result)
            {
                try { _done(result); }
                catch (Exception e) { _owner.Warn("install referrer: " + e.Message); }
                Release();
            }
        }
    }
}
