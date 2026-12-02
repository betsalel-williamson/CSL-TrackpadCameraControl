using System;
using System.IO;
using System.Reflection;
using ColossalFramework.IO;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// On a system with no trackpad capture (Linux today) the mod does nothing. Says so once
    /// the game's UI is up, offers to switch the mod off, and asks for help adding the system.
    /// Uses the game's own Yes / No dialog; the wording is <see cref="UnsupportedPlatform"/>.
    /// "No" is remembered, so the player is asked once.
    /// </summary>
    internal sealed class UnsupportedPlatformAlert : MonoBehaviour
    {
        private const string MarkerName = "TrackpadCameraControlUnsupportedPlatformAlert";
        private const string ConfirmPanelName = "ConfirmPanel";
        private const string DeclinedFileName = "TrackpadCameraControl.unsupported-ok";

        private float _nextTry;
        private bool _asked;
        private bool _rehearsal;

        /// <summary>Asks, if this system has no capture and the player has not already said no.</summary>
        public static void Schedule()
        {
            try
            {
                if (!UnsupportedPlatform.AppliesHere || File.Exists(DeclinedPath))
                {
                    return;
                }

                Start(false);
            }
            catch (Exception ex)
            {
                ModLog.Warn("unsupported platform: check not started: " + ex.Message);
            }
        }

        /// <summary>
        /// Dev builds' game tests: shows the dialog on any system. An answer is only logged:
        /// nothing is switched off or remembered.
        /// </summary>
        internal static void Rehearse()
        {
            Start(true);
        }

        private static string DeclinedPath
        {
            get { return Path.Combine(DataLocation.localApplicationData, DeclinedFileName); }
        }

        private static void Start(bool rehearsal)
        {
            if (GameObject.Find(MarkerName) != null)
            {
                return;
            }

            var marker = new GameObject(MarkerName);
            DontDestroyOnLoad(marker);
            marker.AddComponent<UnsupportedPlatformAlert>()._rehearsal = rehearsal;
        }

        private void Update()
        {
            if (_asked || Time.unscaledTime < _nextTry)
            {
                return;
            }

            _nextTry = Time.unscaledTime + 1f;
            try
            {
                if (
                    UIView.GetAView() == null
                    || UIView.library == null
                    || LoadingManager.instance.m_currentlyLoading
                )
                {
                    return; // the dialog needs the game's UI; try again shortly
                }

                // The game has one Yes / No dialog: wait for any other question to close.
                ConfirmPanel panel = UIView.library.Get<ConfirmPanel>(ConfirmPanelName);
                if (UIView.HasModalInput() || (panel != null && panel.component.isVisible))
                {
                    return;
                }

                _asked = true;
                ModLog.Warn(
                    "unsupported platform: no trackpad capture on this system; asking"
                        + (_rehearsal ? " (rehearsal)" : "")
                );
                ConfirmPanel.ShowModal(
                    UnsupportedPlatform.Title(),
                    UnsupportedPlatform.Message(),
                    (component, answer) => Answered(answer)
                );
            }
            catch (Exception ex)
            {
                ModLog.Warn("unsupported platform: check failed: " + ex.Message);
                Destroy(gameObject);
            }
        }

        /// <summary>
        /// Yes (1) switches the mod off; No (0) leaves it on and is remembered. Closed any
        /// other way (Escape: -1) changes nothing, and the question comes back next time.
        /// </summary>
        private void Answered(int answer)
        {
            ModLog.Info(
                "unsupported platform: answer " + answer + (_rehearsal ? " (rehearsal)" : "")
            );
            try
            {
                if (_rehearsal)
                {
                    return;
                }

                if (answer == 1)
                {
                    PluginManager.PluginInfo mine = PluginManager.instance.FindPluginInfo(
                        Assembly.GetExecutingAssembly()
                    );
                    if (mine != null)
                    {
                        mine.isEnabled = false;
                        DuplicateCopyAlert.SyncContentManagerRows();
                    }
                }
                else if (answer == 0)
                {
                    File.WriteAllText(DeclinedPath, string.Empty);
                }
            }
            catch (Exception ex)
            {
                ModLog.Warn("unsupported platform: could not act on the answer: " + ex.Message);
            }
            finally
            {
                Destroy(gameObject);
            }
        }
    }
}
