using ICities;

namespace TrackpadCameraControl.Rewrite
{
    public class GestureThreading : ThreadingExtensionBase
    {
        // Diagnostics: which thread each of the game's two callbacks runs on, once each.
        private static bool _saidSimulationThread;
        private static bool _saidFrameThread;

        private static string ThreadName()
        {
            System.Threading.Thread thread = System.Threading.Thread.CurrentThread;
            return thread.ManagedThreadId + " (" + (thread.Name ?? "unnamed") + ")";
        }

        public override void OnAfterSimulationTick()
        {
            try
            {
                if (!_saidSimulationThread && ModLog.Diagnostics)
                {
                    _saidSimulationThread = true;
                    ModLog.Detail("threads: camera moves applied on thread " + ThreadName());
                }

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
                if (!_saidFrameThread && ModLog.Diagnostics)
                {
                    _saidFrameThread = true;
                    ModLog.Detail("threads: per-frame update on thread " + ThreadName());
                }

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
