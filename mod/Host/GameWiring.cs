using TrackpadCameraControl.Gestures;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Hands the core library everything it needs from the game: where log lines go, the camera
    /// and selection adapters, key labels and the Debug panel's window. Runs once, before anything
    /// else in the mod.
    /// </summary>
    internal static class GameWiring
    {
        private static bool _installed;

        internal static void Install()
        {
            if (_installed)
            {
                return;
            }

            _installed = true;
            ModLog.GameInfo = Debug.Log;
            ModLog.GameWarn = Debug.LogWarning;
            BuildIdentity.ModAssembly = typeof(Mod).Assembly;

            GameServices.NewCamera = () => new CitiesCameraAdapter();
            GameServices.Selection = CitiesSelectionContext.Instance;
            GameServices.UiContext = GameUiContext.Default;
            GameServices.EnrichModifiers = GameModifierKeys.Enrich;

            GameServices.ZoomKeys = VanillaCameraKeyBindings.ResolveZoomVanillaBindings;
            GameServices.PanKeys = VanillaCameraKeyBindings.ResolvePanVanillaBindings;
            GameServices.RotateKeys = VanillaCameraKeyBindings.ResolveRotateVanillaBindings;
            GameServices.OrbitKeys = VanillaCameraKeyBindings.ResolveOrbitVanillaBindings;

            GameServices.UnityVersion = () => Application.unityVersion;
            GameServices.OperatingSystem = () => SystemInfo.operatingSystem;
            GameServices.DeviceModel = () => SystemInfo.deviceModel;

            GameServices.DebugPanelEnsureBuilt = DebugPanel.EnsurePanelBuilt;
            GameServices.DebugPanelApplyVisibility = DebugPanel.ApplyPanelVisibility;
            GameServices.DebugPanelDestroy = DebugPanel.DestroyPanel;
            GameServices.DebugPanelSettingsChanged = DebugPanel.OnPanelSettingsChanged;
        }
    }
}
