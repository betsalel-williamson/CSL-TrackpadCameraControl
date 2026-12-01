using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    public sealed class ModRuntime
    {
        public ModSettings Settings { get; }
        public GesturePipeline Pipeline { get; }
        public FeelEditor Editor { get; }
        public bool IsActive { get; private set; }

        public ModRuntime(ModSettings settings, IGestureSource source, FeelEditor editor = null)
        {
            Settings = settings ?? new ModSettings();
            IsActive = true;
            Pipeline = new GesturePipeline(Settings, source, GameServices.CreateCamera());
            Editor =
                editor
                ?? new FeelEditor(
                    Settings,
                    FeelEditor.ActiveStore ?? new SettingsStore(SettingsStore.DefaultPath())
                );
        }

        public static bool IsModActive()
        {
            return ModState.Runtime != null && ModState.Runtime.IsActive;
        }

        public void Shutdown()
        {
            IsActive = false;
            try
            {
                Pipeline?.Shutdown();
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("ModRuntime.Shutdown", ex);
            }

            VanillaCameraSuppress.PreciseTrackpadScroll = false;
            VanillaCameraSuppress.MenuOrOverUi = false;
        }
    }
}
