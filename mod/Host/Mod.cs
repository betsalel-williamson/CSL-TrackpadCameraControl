using System;
using System.Globalization;
using System.IO;
using TrackpadCameraControl.Gestures;
#if HAS_CITIES
using CitiesHarmony.API;
using ICities;
#endif

namespace TrackpadCameraControl.Rewrite
{
    public class Mod
#if HAS_CITIES
        : IUserMod
#endif
    {
        public const string E2eInjectEnvVar = "TRACKPAD_E2E_INJECT";
        public const string E2eInjectFlagFileName = "e2e-inject.flag";

        public string Name => OptionsTitle;

        public string Description =>
            "Trackpad camera — pan, pinch zoom, orbit. No middle mouse. macOS and Windows; Linux not supported yet.";

        /// <summary>
        /// The mod's name in Content Manager and on its Options page. A dev build
        /// (<c>install-mod-local.sh --dev</c>) shows the full assembly version, which changes on
        /// every build, so a test build can be told from the released one at a glance.
        /// </summary>
        public static string OptionsTitle
        {
            get { return DebugPanelTitle; }
        }

        public static string DebugPanelTitle
        {
            get
            {
                // Product semver by default; assembly Major.Minor.Build.Revision only when DevBuildIdentity=true.
                string version = BuildInfo.ShowDevBuildIdentity
                    ? GetAssemblyIdentityDisplay()
                    : GetProductVersionDisplay();
                if (string.IsNullOrEmpty(version))
                {
                    return "Trackpad Camera Control (macOS)";
                }

                return "Trackpad Camera Control (macOS) " + version;
            }
        }

        internal static string GetProductVersionDisplay()
        {
            try
            {
                const string product = BuildInfo.ProductVersion;
                if (!string.IsNullOrEmpty(product))
                {
                    return product;
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.GetProductVersionDisplay", ex);
            }

            return null;
        }

        internal static string GetAssemblyBuildTimestampUtcDisplay()
        {
            try
            {
                const string built = BuildInfo.BuildTimestampUtc;
                if (!string.IsNullOrEmpty(built))
                {
                    return built;
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.GetAssemblyBuildTimestampUtcDisplay", ex);
            }

            return null;
        }

        internal static string GetAssemblyIdentityDisplay()
        {
            try
            {
                Version v = typeof(Mod).Assembly.GetName().Version;
                if (v == null)
                {
                    return null;
                }

                return v.ToString();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.GetAssemblyIdentityDisplay", ex);
                return null;
            }
        }

        internal static string GetBuildInfoFooterDisplay()
        {
            if (!BuildInfo.ShowDevBuildIdentity)
            {
                return null;
            }

            string built = GetAssemblyBuildTimestampUtcDisplay();
            if (string.IsNullOrEmpty(built))
            {
                return null;
            }

            return "Built (UTC): " + built;
        }

        internal static string GetBuildInfoPanelDisplay()
        {
            if (!BuildInfo.ShowDevBuildIdentity)
            {
                return null;
            }

            string builtUtc = GetAssemblyBuildTimestampUtcDisplay();
            if (string.IsNullOrEmpty(builtUtc))
            {
                return null;
            }

            if (
                !DateTime.TryParse(
                    builtUtc,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                    out DateTime utc
                )
            )
            {
                return "Built (local): " + builtUtc;
            }

            DateTime local = utc.ToLocalTime();
            return "Built (local): "
                + local.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        public static ModRuntime Runtime { get; private set; }

        public static void ArmCaptureOnLevelLoaded()
        {
            try
            {
                Runtime?.Pipeline?.ArmCapture();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.ArmCaptureOnLevelLoaded", ex);
            }
        }

        public static ModSettings Settings => Runtime?.Settings ?? EnsureSettingsInternal();

        public static FeelEditor Editor => Runtime?.Editor ?? EnsureEditorInternal();

        private static ModSettings _settingsCache;
        private static FeelEditor _editorCache;

        private static ModSettings EnsureSettingsInternal()
        {
            if (_settingsCache == null)
            {
                if (FeelEditor.ActiveStore == null)
                {
                    FeelEditor.ActiveStore = new SettingsStore(SettingsStore.DefaultPath());
                }

                _settingsCache = FeelEditor.ActiveStore.LoadOrFactory();
            }

            return _settingsCache;
        }

        private static FeelEditor EnsureEditorInternal()
        {
            if (Runtime?.Editor != null)
            {
                return Runtime.Editor;
            }

            if (_editorCache == null)
            {
                ModSettings settings = EnsureSettingsInternal();
                _editorCache = new FeelEditor(settings, FeelEditor.ActiveStore);
            }

            return _editorCache;
        }

        public void OnEnabled()
        {
#if HAS_CITIES
            DevTools.StartLog();
#endif
            try
            {
                EnsureSettingsInternal();
                ModSettings settings = _settingsCache;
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

                _editorCache = new FeelEditor(settings, FeelEditor.ActiveStore);
                Runtime = new ModRuntime(settings, source, _editorCache);
                if (source is NoopGestureSource)
                {
                    Runtime.Pipeline.LogUnsupportedCaptureOnce();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnEnabled", ex);
                // Fail soft: never retry AppKit construction — use noop so enable succeeds.
                EnsureSettingsInternal();
                _editorCache = new FeelEditor(_settingsCache, FeelEditor.ActiveStore);
                Runtime = new ModRuntime(
                    _settingsCache,
                    GesturePipeline.CreateFailSoftCaptureSource(),
                    _editorCache
                );
                Runtime.Pipeline.LogUnsupportedCaptureOnce();
            }

#if HAS_CITIES
            try
            {
                HarmonyHelper.DoOnHarmonyReady(Patcher.PatchAll);
                if (!HarmonyHelper.IsHarmonyInstalled)
                {
                    Patcher.LogHarmonyMissingOnce();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnEnabled#2", ex);
                Patcher.LogHarmonyMissingOnce();
            }

            DuplicateCopyAlert.Watch();
            DevTools.Attach();

            try
            {
                DebugHost.EnsureCreated(Editor);
                DebugHost.ApplyVisibility();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnEnabled#3", ex);
            }
#endif
        }

        public void OnDisabled()
        {
#if HAS_CITIES
            try
            {
                if (HarmonyHelper.IsHarmonyInstalled)
                {
                    Patcher.UnpatchAll();
                }
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnDisabled", ex);
            }

            DuplicateCopyAlert.Unwatch();
            DevTools.Detach();

            try
            {
                DebugHost.Destroy();
                VanillaCameraKeyLabelsWatch.Unhook();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnDisabled#2", ex);
            }
#endif
            VanillaCameraSuppress.PreciseTrackpadScroll = false;
            VanillaCameraSuppress.MenuOrOverUi = false;
            try
            {
                FeelEditor.FlushStore(true);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnDisabled#3", ex);
            }

            try
            {
                Runtime?.Shutdown();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnDisabled#4", ex);
            }

            Runtime = null;
            _settingsCache = null;
            _editorCache = null;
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
                ModLog.WarnOnce("Mod.IsE2eInjectEnabled", ex);
            }

            return false;
        }

#if HAS_CITIES
        public void OnSettingsUI(UIHelperBase helper)
        {
            if (helper == null)
            {
                return;
            }

            OptionsHost.Build(helper, EnsureEditorInternal());
        }
#endif
    }
}
