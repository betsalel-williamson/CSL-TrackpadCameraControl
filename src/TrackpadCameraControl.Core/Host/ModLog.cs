using System;
using System.Collections.Generic;

namespace TrackpadCameraControl.Rewrite
{
    public static class ModLog
    {
        public const string Prefix = "[TrackpadCameraControl] ";

        internal static Action<string> TestSink;

        /// <summary>
        /// Where lines go in the game: the mod sets these to Unity's log when it is switched on.
        /// This library has no game reference, so until then lines reach only the dev file.
        /// </summary>
        public static Action<string> GameInfo;

        public static Action<string> GameWarn;

        /// <summary>
        /// Dev builds only: every line is also appended here, so the game test driver can read
        /// results without the game's shared log. Null (the default) writes no file.
        /// </summary>
        internal static string FilePath;

        private static readonly object FileGate = new object();

        private static void AppendToFile(string line)
        {
            string path = FilePath;
            if (path == null)
            {
                return;
            }

            try
            {
                lock (FileGate)
                {
                    System.IO.File.AppendAllText(path, line + Environment.NewLine);
                }
            }
            catch
            {
                // No log: this is the logger failing to write its own file.
            }
        }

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

            AppendToFile(message);
            Action<string> game = GameInfo;
            if (game != null)
            {
                game(Prefix + message);
            }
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

            AppendToFile("WARN " + message);
            Action<string> game = GameWarn;
            if (game != null)
            {
                game(Prefix + message);
            }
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

        /// <summary>
        /// Whether detail beyond start, stop and failures is logged: every gesture, and capture
        /// traces. Off in a released build unless the player switches it on; always on in a dev
        /// build. Code on a per-gesture path asks this before building a message.
        /// </summary>
        public static bool Diagnostics { get; set; }

        /// <summary>A line that is only wanted while <see cref="Diagnostics"/> is on.</summary>
        public static void Detail(string message)
        {
            if (Diagnostics)
            {
                Info(message);
            }
        }

        public static void CaptureTrace(string message)
        {
            if (!(Diagnostics || IsCaptureTraceEnabled()) || message == null)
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
