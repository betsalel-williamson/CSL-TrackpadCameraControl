using ICities;

namespace TrackpadCameraControl.Rewrite
{
    public class GestureThreading : ThreadingExtensionBase
    {
        public override void OnAfterSimulationTick()
        {
            try
            {
                Mod.Runtime?.Pipeline?.Tick();
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("GestureThreading.OnAfterSimulationTick", ex);
            }
        }

        public override void OnUpdate(float realTimeDelta, float simulationTimeDelta)
        {
            _ = realTimeDelta;
            _ = simulationTimeDelta;
            try
            {
                Mod.Runtime?.Pipeline?.OnFrame();
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("GestureThreading.OnUpdate#3", ex);
            }

            try
            {
                GameUiSelection.ProcessMouseDown();
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("GestureThreading.OnUpdate", ex);
            }

            try
            {
                DebugPanel.ProcessPanelFocusVisual();
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("GestureThreading.OnUpdate#2", ex);
            }
        }
    }
}
