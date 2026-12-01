#if HAS_CITIES
using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Applies the mod's Harmony patches one at a time and removes only those it applied.
    /// The patch methods are <see cref="Patches"/>; the game methods come from
    /// <see cref="GameInternals"/>.
    /// </summary>
    public static class Patcher
    {
        public const string HarmonyId = "com.betsalel.trackpadcameracontrol.rewrite";

        private static bool patched;
        private static bool harmonyMissingLogged;

        // Each patch this copy applied, as (game method, our method). Only these are removed
        // when the mod is switched off: another copy, or another mod under the same id, keeps its own.
        private static readonly List<KeyValuePair<MethodBase, MethodInfo>> OwnPatches =
            new List<KeyValuePair<MethodBase, MethodInfo>>();

        public static void PatchAll()
        {
            if (patched)
            {
                return;
            }

            patched = true;
            int attempted = 0;
            int applied = 0;
            try
            {
                Harmony harmony = new Harmony(HarmonyId);
                TryPatch(
                    harmony,
                    GameInternals.Input.CameraScrollWheel,
                    "CameraScrollWheelPrefix",
                    null,
                    ref attempted,
                    ref applied
                );
                TryPatch(
                    harmony,
                    GameInternals.Input.UiWheelDelivery,
                    "UiWheelPrefix",
                    null,
                    ref attempted,
                    ref applied
                );
                TryPatch(
                    harmony,
                    GameInternals.Input.CameraMouse,
                    "CameraMousePrefix",
                    "CameraMousePostfix",
                    ref attempted,
                    ref applied
                );
                TryPatch(
                    harmony,
                    GameInternals.KeymappingPanel.Refresh,
                    null,
                    "KeyLabelsChangedPostfix",
                    ref attempted,
                    ref applied
                );
                TryPatch(
                    harmony,
                    GameInternals.KeymappingPanel.Reset,
                    null,
                    "KeyLabelsChangedPostfix",
                    ref attempted,
                    ref applied
                );
                TryPatch(
                    harmony,
                    GameInternals.KeymappingPanel.Clear,
                    null,
                    "KeyLabelsChangedPostfix",
                    ref attempted,
                    ref applied
                );
                TryPatch(
                    harmony,
                    GameInternals.Input.KeyBindingSetter,
                    null,
                    "KeyBindingChangedPostfix",
                    ref attempted,
                    ref applied
                );
            }
            catch (Exception ex)
            {
                LogHarmonyMissingOnce("patch failed: " + ex.Message);
            }

            if (applied == attempted)
            {
                ModLog.Info("harmony: " + applied + " of " + attempted + " patches applied");
            }
            else
            {
                ModLog.Warn("harmony: " + applied + " of " + attempted + " patches applied");
            }

            GameInternals.LogMissingOnce();
        }

        /// <summary>
        /// Applies one patch. A missing target or a failure is logged by name and costs only
        /// that patch; the rest still apply.
        /// </summary>
        private static void TryPatch(
            Harmony harmony,
            MethodBase target,
            string prefixName,
            string postfixName,
            ref int attempted,
            ref int applied
        )
        {
            attempted++;
            string label = prefixName ?? postfixName;
            if (target == null)
            {
                ModLog.Warn("harmony: no game method to patch for " + label);
                return;
            }

            try
            {
                MethodInfo prefix = Own(prefixName);
                MethodInfo postfix = Own(postfixName);
                harmony.Patch(
                    target,
                    prefix: prefix == null ? null : new HarmonyMethod(prefix),
                    postfix: postfix == null ? null : new HarmonyMethod(postfix)
                );
                if (prefix != null)
                {
                    OwnPatches.Add(new KeyValuePair<MethodBase, MethodInfo>(target, prefix));
                }

                if (postfix != null)
                {
                    OwnPatches.Add(new KeyValuePair<MethodBase, MethodInfo>(target, postfix));
                }

                applied++;
            }
            catch (Exception ex)
            {
                ModLog.Warn(
                    "harmony: patch "
                        + label
                        + " on "
                        + target.DeclaringType.Name
                        + "."
                        + target.Name
                        + " failed: "
                        + ex.Message
                );
            }
        }

        private static MethodInfo Own(string name)
        {
            if (name == null)
            {
                return null;
            }

            MethodInfo method = typeof(Patches).GetMethod(name);
            if (method == null)
            {
                throw new MissingMethodException("Patches." + name);
            }

            return method;
        }

        /// <summary>
        /// Puts this copy's patches back after another copy of the mod was switched off. A copy
        /// from before 1.1.0 removes every patch under the shared Harmony id, this copy's too.
        /// </summary>
        public static void Reapply()
        {
            UnpatchAll(); // any of ours that survived, so none is applied twice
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
                foreach (KeyValuePair<MethodBase, MethodInfo> patch in OwnPatches)
                {
                    try
                    {
                        harmony.Unpatch(patch.Key, patch.Value);
                    }
                    catch (Exception ex)
                    {
                        // Keep removing the rest.
                        ModLog.WarnOnce("Patcher.UnpatchAll." + patch.Value.Name, ex);
                    }
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patcher.UnpatchAll", ex);
            }

            OwnPatches.Clear();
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

    /// <summary>
    /// The methods Harmony runs around the game's. Public and static so Harmony can call them;
    /// each is applied by name in <see cref="Patcher.PatchAll"/>.
    /// </summary>
    public static class Patches
    {
        /// <summary>The wheel zooming the game's camera: held back while a trackpad scroll pans.</summary>
        public static bool CameraScrollWheelPrefix()
        {
            try
            {
                return InputGates.ShouldRunVanillaScrollWheel();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patches.CameraScrollWheelPrefix", ex);
                return true; // fail soft: the game keeps its wheel
            }
        }

        /// <summary>The wheel as the game hands it to the control under the pointer, then up its parents.</summary>
        public static bool UiWheelPrefix()
        {
            try
            {
                return InputGates.ShouldRunUiMouseWheel();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patches.UiWheelPrefix", ex);
                return true; // fail soft: the game's UI keeps its wheel
            }
        }

        public static bool CameraMousePrefix()
        {
            try
            {
                return InputGates.ShouldRunVanillaMouseEvents();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patches.CameraMousePrefix", ex);
                return true; // fail soft: the game keeps its mouse
            }
        }

        /// <summary>Hands the orbit the gestures asked for to the game's camera as a turning speed.</summary>
        public static void CameraMousePostfix()
        {
            try
            {
                if (!InputGates.ShouldFlushPendingOrbit())
                {
                    return;
                }

                ICameraController camera = Mod.Runtime?.Pipeline?.Camera;
                if (camera == null)
                {
                    return;
                }

                camera.FlushPendingAngleVelocity(Time.deltaTime);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patches.CameraMousePostfix", ex);
            }
        }

        /// <summary>The Options pages refreshed, reset or cleared the key bindings.</summary>
        public static void KeyLabelsChangedPostfix()
        {
            try
            {
                VanillaCameraKeyLabelsWatch.NotifyLabelsChangedFromGame();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patches.KeyLabelsChangedPostfix", ex);
            }
        }

        /// <summary>One key binding changed: only the camera's matter.</summary>
        public static void KeyBindingChangedPostfix(SavedInputKey __instance)
        {
            try
            {
                if (!VanillaCameraKeyLabels.IsWatchedCameraKey(__instance))
                {
                    return;
                }

                VanillaCameraKeyLabelsWatch.NotifyLabelsChangedFromGame();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Patches.KeyBindingChangedPostfix", ex);
            }
        }
    }
}
#endif
