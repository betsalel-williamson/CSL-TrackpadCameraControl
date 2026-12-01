using ICities;

namespace TrackpadCameraControl.Rewrite
{
    public class LoadingExtension : LoadingExtensionBase
    {
        public override void OnLevelLoaded(LoadMode mode)
        {
            try
            {
                if (
                    mode == LoadMode.NewGame
                    || mode == LoadMode.LoadGame
                    || mode == LoadMode.NewGameFromScenario
                    || mode == LoadMode.LoadScenario
                    || mode == LoadMode.NewAsset
                    || mode == LoadMode.LoadAsset
                )
                {
                    GameWiring.Install();
                    Mod.ArmCaptureOnLevelLoaded();
                    DuplicateCopyAlert.Schedule(); // asks again if the question was closed unanswered
                    DebugHost.EnsureCreated();
                    DebugHost.ApplyVisibility();
                }
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("LoadingExtension.OnLevelLoaded", ex);
            }
        }

        public override void OnLevelUnloading()
        {
            try
            {
                FeelEditor.FlushStore(true);
                DebugHost.Destroy();
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("LoadingExtension.OnLevelUnloading", ex);
            }
        }
    }
}
