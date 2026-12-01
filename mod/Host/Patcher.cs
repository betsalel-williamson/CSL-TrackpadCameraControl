#if HAS_CITIES
using System;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using HarmonyLib;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Harmony patches: scroll suppress (camera and unselected UI) + orbit flush, plus Options keymapping label watch.
    /// </summary>
    public static class Patcher
    {
        public const string HarmonyId = "com.betsalel.trackpadcameracontrol.rewrite";

        private static bool patched;
        private static bool harmonyMissingLogged;

        public static void PatchAll()
        {
            if (patched)
            {
                return;
            }

            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                harmony.PatchAll(typeof(Patcher).Assembly);
                patched = true;
            }
            catch (Exception ex)
            {
                LogHarmonyMissingOnce("patch failed: " + ex.Message);
            }

            GameInternals.LogMissingOnce();
        }

        /// <summary>
        /// Puts this copy's patches back after another copy of the mod, switched off, removed
        /// every patch under the shared Harmony id.
        /// </summary>
        public static void Reapply()
        {
            patched = false;
            PatchAll();
            ModLog.Info("patches reapplied");
        }

        public static void UnpatchAll()
        {
            if (!patched)
            {
                return;
            }

            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                harmony.UnpatchAll(HarmonyId);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patcher.UnpatchAll", ex);
            }

            patched = false;
        }

        public static void LogHarmonyMissingOnce()
        {
            LogHarmonyMissingOnce(null);
        }

        public static void LogHarmonyMissingOnce(string detail)
        {
            if (harmonyMissingLogged)
            {
                return;
            }

            harmonyMissingLogged = true;
            string line =
                "TrackpadCameraControl.Rewrite: Cities Harmony is not ready. Two-finger pan may still fight vanilla scroll-zoom. Subscribe to Cities Harmony and re-enable this mod.";
            if (!string.IsNullOrEmpty(detail))
            {
                line = line + " (" + detail + ")";
            }

            try
            {
                Debug.LogWarning(line);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patcher.LogHarmonyMissingOnce", ex);
            }
        }
    }

    [HarmonyPatch(typeof(CameraController), "HandleScrollWheelEvent")]
    internal static class HandleScrollWheelEventPatch
    {
        public static bool Prefix()
        {
            return InputGates.ShouldRunVanillaScrollWheel();
        }
    }

    /// <summary>The wheel as the game hands it to the control under the pointer, then up its parents.</summary>
    [HarmonyPatch(typeof(UIComponent), "OnMouseWheelEvenIfInactive")]
    internal static class UiMouseWheelPatch
    {
        public static bool Prefix()
        {
            try
            {
                return InputGates.ShouldRunUiMouseWheel();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patcher.Prefix", ex);
                return true; // fail soft: the game's UI keeps its wheel
            }
        }
    }

    [HarmonyPatch(typeof(CameraController), "HandleMouseEvents")]
    internal static class HandleMouseEventsPatch
    {
        public static bool Prefix()
        {
            return InputGates.ShouldRunVanillaMouseEvents();
        }

        public static void Postfix()
        {
            if (!InputGates.ShouldFlushPendingOrbit())
            {
                return;
            }

            try
            {
                ICameraController camera = Mod.Runtime?.Pipeline?.Camera;
                if (camera == null)
                {
                    return;
                }

                camera.FlushPendingAngleVelocity(Time.deltaTime);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patcher.Postfix", ex);
            }
        }
    }

    [HarmonyPatch]
    internal static class OptionsKeymappingPanelRefreshPatch
    {
        private static MethodBase TargetMethod()
        {
            return GameInternals.KeymappingPanel.Refresh;
        }

        public static void Postfix()
        {
            VanillaCameraKeyLabelsWatch.NotifyLabelsChangedFromGame();
        }
    }

    [HarmonyPatch]
    internal static class OptionsKeymappingPanelResetPatch
    {
        private static MethodBase TargetMethod()
        {
            return GameInternals.KeymappingPanel.Reset;
        }

        public static void Postfix()
        {
            VanillaCameraKeyLabelsWatch.NotifyLabelsChangedFromGame();
        }
    }

    [HarmonyPatch]
    internal static class OptionsKeymappingPanelClearPatch
    {
        private static MethodBase TargetMethod()
        {
            return GameInternals.KeymappingPanel.Clear;
        }

        public static void Postfix()
        {
            VanillaCameraKeyLabelsWatch.NotifyLabelsChangedFromGame();
        }
    }

    [HarmonyPatch(typeof(SavedInputKey), "value", MethodType.Setter)]
    internal static class SavedInputKeyValueSetterPatch
    {
        public static void Postfix(SavedInputKey __instance)
        {
            if (!VanillaCameraKeyLabels.IsWatchedCameraKey(__instance))
            {
                return;
            }

            VanillaCameraKeyLabelsWatch.NotifyLabelsChangedFromGame();
        }
    }
}
#endif
