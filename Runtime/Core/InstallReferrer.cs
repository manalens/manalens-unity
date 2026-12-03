using System;
using System.Collections.Generic;

namespace ManalensSdk
{
    /// <summary>
    /// The answer of the Google Play Install Referrer API (P-3032): the
    /// response code of InstallReferrerClient.startConnection and, when it is
    /// Ok, the values of ReferrerDetails.
    /// </summary>
    public sealed class InstallReferrerResult
    {
        /// <summary>InstallReferrerClient.InstallReferrerResponse (InstallReferrer.Ok and the other constants).</summary>
        public int ResponseCode;
        /// <summary>ReferrerDetails.getInstallReferrer(), for example utm_source=google-play&amp;utm_medium=organic.</summary>
        public string Referrer;
        /// <summary>ReferrerDetails.getReferrerClickTimestampSeconds(); 0: unknown.</summary>
        public long ReferrerClickSeconds;
        /// <summary>ReferrerDetails.getInstallBeginTimestampSeconds(); 0: unknown.</summary>
        public long InstallBeginSeconds;
    }

    /// <summary>
    /// The engine's access to the Google Play Install Referrer API. The Unity
    /// layer implements it on Android (AndroidJavaProxy); tests give a fake.
    /// </summary>
    public interface IInstallReferrerSource
    {
        /// <summary>
        /// Starts one asynchronous query. Calls <c>done</c> at most once, from
        /// any thread, with the answer. Never calling it means "no answer": the
        /// SDK asks again at the next launch. Must not throw; a throw also
        /// counts as no answer.
        /// </summary>
        void Query(Action<InstallReferrerResult> done);
    }

    /// <summary>
    /// The rules of sdks/SPEC.md "Android install referrer": when the SDK
    /// asks, what it remembers in the state file, and the event it sends.
    /// </summary>
    public static class InstallReferrer
    {
        /// <summary>The track event that carries the referrer.</summary>
        public const string EventName = "install_referrer";
        /// <summary>The state file key: absent until the SDK must never ask again.</summary>
        public const string StateKey = "install_referrer.done";
        /// <summary>The referrer is cut to the collector's limit for a property value.</summary>
        public const int MaxReferrerLength = 1024;

        // InstallReferrerClient.InstallReferrerResponse.
        public const int ServiceDisconnected = -1;
        public const int Ok = 0;
        public const int ServiceUnavailable = 1;
        public const int FeatureNotSupported = 2;
        public const int DeveloperError = 3;
        public const int PermissionError = 4;

        /// <summary>
        /// true when the SDK asks Play at this launch: an Android build from the
        /// Play Store (storefront play, or no storefront), and no earlier answer
        /// that ends the asking (doneState is the saved StateKey value, "" when
        /// absent). Consent is checked by the caller.
        /// </summary>
        public static bool ShouldAsk(string platform, string storefront, string doneState)
        {
            if (platform != "android") return false;
            if (!string.IsNullOrEmpty(storefront) && storefront != "play") return false;
            return string.IsNullOrEmpty(doneState);
        }

        /// <summary>
        /// The value to save as StateKey after an answer, or null to ask again at
        /// the next launch. Ok: "sent". FeatureNotSupported: "not_supported".
        /// DeveloperError: "developer_error". ServiceUnavailable,
        /// ServiceDisconnected, PermissionError and any other code: null.
        /// </summary>
        public static string DoneState(int responseCode)
        {
            switch (responseCode)
            {
                case Ok: return "sent";
                case FeatureNotSupported: return "not_supported";
                case DeveloperError: return "developer_error";
                default: return null;
            }
        }

        /// <summary>
        /// The properties of the install_referrer event: referrer (cleaned and
        /// cut to 1024 characters; left out when empty), referrer_click_s and
        /// install_begin_s (left out when 0 or less).
        /// </summary>
        public static Dictionary<string, object> Properties(InstallReferrerResult result)
        {
            var properties = new Dictionary<string, object>();
            if (result == null) return properties;
            var referrer = DeviceDetails.Clean(result.Referrer, MaxReferrerLength);
            if (referrer != null) properties["referrer"] = referrer;
            if (result.ReferrerClickSeconds > 0) properties["referrer_click_s"] = result.ReferrerClickSeconds;
            if (result.InstallBeginSeconds > 0) properties["install_begin_s"] = result.InstallBeginSeconds;
            return properties;
        }
    }
}
