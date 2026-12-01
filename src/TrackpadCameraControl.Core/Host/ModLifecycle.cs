using System;
using System.IO;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Switching the mod on and off, minus the steps that need the game (Harmony patches, the
    /// loaded-twice alert, dev tools). The mod's <c>Mod</c> class calls these around those steps,
    /// and unit tests call them directly.
    /// </summary>
    public static class ModLifecycle
    {
        public const string E2eInjectEnvVar = "TRACKPAD_E2E_INJECT";
        public const string E2eInjectFlagFileName = "e2e-inject.flag";

        /// <summary>Loads settings, picks the gesture source and starts the runtime.</summary>
        public static void StartRuntime()
        {
            try
            {
                ModSettings settings = ModState.EnsureSettings();
                IGestureSource source;
                if (IsE2eInjectEnabled())
                {
                    ModLog.Info("mod enabled capture=inject");
                    source = new InjectGestureSource();
                }
                else if (!GesturePipeline.IsCaptureSupported())
                {
                    ModLog.Info("mod enabled capture=noop (no trackpad capture on this platform)");
                    source = GesturePipeline.CreateFailSoftCaptureSource();
                }
                else
                {
                    ModLog.Info("mod enabled capture=" + GesturePipeline.CaptureName());
                    source = GesturePipeline.CreateDefaultCaptureSource();
                }

                ModState.Runtime = new ModRuntime(settings, source, ModState.NewEditor());
                if (source is NoopGestureSource)
                {
                    ModState.Runtime.Pipeline.LogUnsupportedCaptureOnce();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("ModLifecycle.StartRuntime", ex);
                // Fail soft: never retry building the capture source — use noop so enable succeeds.
                ModSettings fallback = ModState.EnsureSettings();
                ModState.Runtime = new ModRuntime(
                    fallback,
                    GesturePipeline.CreateFailSoftCaptureSource(),
                    ModState.NewEditor()
                );
                ModState.Runtime.Pipeline.LogUnsupportedCaptureOnce();
            }
        }

        public static void ShowDebugPanel()
        {
            try
            {
                DebugHost.EnsureCreated(ModState.Editor);
                DebugHost.ApplyVisibility();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("ModLifecycle.ShowDebugPanel", ex);
            }
        }

        /// <summary>Closes the Debug panel, saves settings, stops the runtime and forgets it all.</summary>
        public static void Stop()
        {
            try
            {
                DebugHost.Destroy();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("ModLifecycle.Stop", ex);
            }

            VanillaCameraSuppress.PreciseTrackpadScroll = false;
            VanillaCameraSuppress.MenuOrOverUi = false;
            try
            {
                FeelEditor.FlushStore(true);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("ModLifecycle.Stop#2", ex);
            }

            try
            {
                if (ModState.Runtime != null)
                {
                    ModState.Runtime.Shutdown();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("ModLifecycle.Stop#3", ex);
            }

            ModState.Clear();
            FeelEditor.ActiveStore = null;
            InputGates.Context = null;
            ModLog.ClearTestSink();
            FeelEditor.ResetSettingsChangedHandlers();
        }

        public static bool IsE2eInjectEnabled()
        {
            try
            {
                string env = Environment.GetEnvironmentVariable(E2eInjectEnvVar);
                if (
                    !string.IsNullOrEmpty(env)
                    && (
                        env == "1"
                        || env.Equals("true", StringComparison.OrdinalIgnoreCase)
                        || env.Equals("yes", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    return true;
                }

                string tmp = Environment.GetEnvironmentVariable("TMPDIR");
                if (string.IsNullOrEmpty(tmp))
                {
                    tmp = Path.GetTempPath();
                }

                if (File.Exists(Path.Combine(tmp, E2eInjectFlagFileName)))
                {
                    return true;
                }

                string asmDir = E2eInjectFileProtocol.ModDirectory();
                if (
                    !string.IsNullOrEmpty(asmDir)
                    && File.Exists(Path.Combine(asmDir, E2eInjectFlagFileName))
                )
                {
                    return true;
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("ModLifecycle.IsE2eInjectEnabled", ex);
            }

            return false;
        }
    }
}
