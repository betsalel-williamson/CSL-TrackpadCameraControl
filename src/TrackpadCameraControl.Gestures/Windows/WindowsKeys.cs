using System.Runtime.InteropServices;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>Native (Windows). The modifier keys held right now, as gesture modifiers.</summary>
    internal static class WindowsKeys
    {
        private const int VkShift = 0x10;
        private const int VkControl = 0x11;
        private const int VkMenu = 0x12;
        private const int VkLWin = 0x5B;
        private const int VkRWin = 0x5C;

        public static uint Modifiers()
        {
            uint mods = 0;
            if (GetKeyState(VkMenu) < 0)
            {
                mods |= (uint)GestureModifiers.Option;
            }

            if (GetKeyState(VkShift) < 0)
            {
                mods |= (uint)GestureModifiers.Shift;
            }

            if (GetKeyState(VkControl) < 0)
            {
                mods |= (uint)GestureModifiers.Control;
            }

            if (GetKeyState(VkLWin) < 0 || GetKeyState(VkRWin) < 0)
            {
                mods |= (uint)GestureModifiers.Command;
            }

            return mods;
        }

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int virtualKey);
    }
}
