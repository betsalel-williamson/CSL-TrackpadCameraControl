using System;
using CitiesHarmony.API;
using ColossalFramework;
using ICities;

namespace TrackpadCameraControl.Rewrite
{
    public class Mod : IUserMod
    {
        public string Name => OptionsTitle;

        public string Description => BuildIdentity.Description;

        public static string OptionsTitle
        {
            get { return BuildIdentity.OptionsTitle; }
        }

        public static string DebugPanelTitle
        {
            get { return BuildIdentity.DebugPanelTitle; }
        }

        public static ModRuntime Runtime
        {
            get { return ModState.Runtime; }
            private set { ModState.Runtime = value; }
        }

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

        public static ModSettings Settings
        {
            get { return ModState.Settings; }
        }

        public static FeelEditor Editor
        {
            get { return ModState.Editor; }
        }

        static Mod()
        {
            GameWiring.Install();
        }

        public void OnEnabled()
        {
            GameWiring.Install();
            DevTools.StartLog();
            ModLog.Info(
                "assemblies mod="
                    + typeof(Mod).Assembly.GetName().Version
                    + " core="
                    + typeof(ModState).Assembly.GetName().Version
            );
            ModLifecycle.StartRuntime();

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
            UnsupportedPlatformAlert.Schedule();
            DevTools.Attach();

            // The panel belongs to a loaded city, which builds it when it loads. Build it here
            // only when the mod is switched on (or reloaded) with a city already open; in the
            // main menu there is no camera for it to tune.
            if (
                Singleton<LoadingManager>.exists
                && Singleton<LoadingManager>.instance.m_loadingComplete
            )
            {
                ModLifecycle.ShowDebugPanel();
            }
        }

        public void OnDisabled()
        {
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
                VanillaCameraKeyLabelsWatch.Unhook();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("Mod.OnDisabled#2", ex);
            }

            ModLifecycle.Stop();
        }

        public static bool IsE2eInjectEnabled()
        {
            return ModLifecycle.IsE2eInjectEnabled();
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            if (helper == null)
            {
                return;
            }

            FeelHostBinder.BindOptionsCatalog(helper, ModState.EnsureEditor());
        }
    }
}
