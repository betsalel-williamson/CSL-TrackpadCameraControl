using System;
using System.IO;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// What only a dev build (<c>install-mod-local.sh --dev</c>) gets: the mod's own log file and
    /// the game test runner. A released build does none of this.
    /// </summary>
    internal static class DevTools
    {
        private const string ObjectName = "TrackpadCameraControlDevTools";

        internal static bool Enabled
        {
            get { return BuildInfo.ShowDevBuildIdentity; }
        }

        /// <summary>
        /// The dev log: <c>trackpad-camera-control.log</c> in <c>$TMPDIR</c>, or in the system's
        /// temporary folder where that is not set (Windows: <c>%TEMP%</c>).
        /// </summary>
        internal static string LogPath
        {
            get
            {
                string tmp = Environment.GetEnvironmentVariable("TMPDIR");
                if (string.IsNullOrEmpty(tmp))
                {
                    tmp = Path.GetTempPath();
                }

                return Path.Combine(tmp, "trackpad-camera-control.log");
            }
        }

        /// <summary>Starts a fresh log file for this load of the mod.</summary>
        internal static void StartLog()
        {
            if (!Enabled)
            {
                return;
            }

            try
            {
                string path = LogPath;
                File.WriteAllText(path, string.Empty);
                ModLog.FilePath = path;
                ModLog.Info("dev build " + (BuildIdentity.GetAssemblyIdentityDisplay() ?? "?"));
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("DevTools.StartLog", ex);
            }
        }

        internal static void Attach()
        {
            if (!Enabled)
            {
                return;
            }

            try
            {
                Detach();
                var host = new GameObject(ObjectName);
                UnityEngine.Object.DontDestroyOnLoad(host);
                host.AddComponent<UiTestRunner>();
                host.AddComponent<DevCameraMonitor>();
                ModLog.Info("uitest: runner ready, watching " + UiTestRunner.TriggerPath);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("DevTools.Attach", ex);
            }
        }

        internal static void Detach()
        {
            try
            {
                GameObject host = GameObject.Find(ObjectName);
                if (host != null)
                {
                    UnityEngine.Object.Destroy(host);
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("DevTools.Detach", ex);
            }
        }
    }
}
