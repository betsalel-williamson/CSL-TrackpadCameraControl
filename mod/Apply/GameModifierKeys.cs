using TrackpadCameraControl.Gestures;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Merge Unity keyboard modifier state into capture frames (Cities adapter under Apply/).
    /// The capture source already supplies the modifiers held when the gesture arrived; this
    /// OR-merge covers held-key edge cases when those lag game focus. The key between Control
    /// and Alt is Command on a Mac keyboard and the Windows key on a Windows one.
    /// </summary>
    public static class GameModifierKeys
    {
        public static GestureFrame Enrich(GestureFrame frame)
        {
            try
            {
                uint mods = frame.modifiers;
                if (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))
                {
                    mods |= (uint)GestureModifiers.Option;
                }

                if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                {
                    mods |= (uint)GestureModifiers.Shift;
                }

                if (
                    Input.GetKey(KeyCode.LeftCommand)
                    || Input.GetKey(KeyCode.RightCommand)
                    || Input.GetKey(KeyCode.LeftWindows)
                    || Input.GetKey(KeyCode.RightWindows)
                )
                {
                    mods |= (uint)GestureModifiers.Command;
                }

                if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
                {
                    mods |= (uint)GestureModifiers.Control;
                }

                frame.modifiers = mods;
            }
            catch (System.Exception ex)
            {
                ModLog.WarnOnce("GameModifierKeys.Enrich", ex);
            }
            return frame;
        }
    }
}
