using System;
using System.Collections.Generic;
#if HAS_CITIES
using UnityEngine;
#endif

namespace TrackpadCameraControl.Rewrite
{
    public static class ModLog
    {
        public const string Prefix = "[TrackpadCameraControl] ";

        internal static Action<string> TestSink;

        public static void Info(string message)
        {
            if (message == null)
            {
                return;
            }

            Action<string> sink = TestSink;
            if (sink != null)
            {
                sink(Prefix + message);
                return;
            }

#if HAS_CITIES
            Debug.Log(Prefix + message);
#endif
        }

        /// <summary>Something went wrong but the mod carries on.</summary>
        public static void Warn(string message)
        {
            if (message == null)
            {
                return;
            }

            Action<string> sink = TestSink;
            if (sink != null)
            {
                sink(Prefix + "WARN " + message);
                return;
            }

#if HAS_CITIES
            Debug.LogWarning(Prefix + message);
#endif
        }

        /// <summary>
        /// Reports an exception the caller is about to swallow, the first time it happens at
        /// <paramref name="site"/> only. Safe on paths that run every frame or every tick, from
        /// either the main or the simulation thread. Never throws.
        /// </summary>
        public static void WarnOnce(string site, Exception ex)
        {
            try
            {
                lock (WarnedSites)
                {
                    if (WarnedSites.ContainsKey(site ?? string.Empty))
                    {
                        return;
                    }

                    WarnedSites[site ?? string.Empty] = true;
                }

                string what = ex == null ? "unknown error" : ex.GetType().Name + ": " + ex.Message;
                Warn(site + " failed (reported once): " + what);
            }
            catch
            {
                // The logger must not add a failure of its own to the one it is reporting.
            }
        }

        public static void CaptureTrace(string message)
        {
            if (!IsCaptureTraceEnabled() || message == null)
            {
                return;
            }

            Info(message);
        }

        internal static void ClearTestSink()
        {
            TestSink = null;
        }

        internal static void ResetWarnOnce()
        {
            lock (WarnedSites)
            {
                WarnedSites.Clear();
            }
        }

        private static readonly Dictionary<string, bool> WarnedSites =
            new Dictionary<string, bool>();

        private static bool? _captureTraceEnabled;

        private static bool IsCaptureTraceEnabled()
        {
            if (_captureTraceEnabled.HasValue)
            {
                return _captureTraceEnabled.Value;
            }

            bool enabled = false;
            try
            {
                string env = Environment.GetEnvironmentVariable("TRACKPAD_CAPTURE_TRACE");
                enabled =
                    env == "1"
                    || string.Equals(env, "true", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(env, "yes", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                // No log: this is the logger reading its own switch.
                enabled = false;
            }

            _captureTraceEnabled = enabled;
            return enabled;
        }
    }
}
