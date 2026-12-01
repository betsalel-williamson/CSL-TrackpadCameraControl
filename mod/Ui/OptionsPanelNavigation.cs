using System;
using ColossalFramework.UI;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>Open Cities Options focused on this mod's settings category when possible.</summary>
    internal static class OptionsPanelNavigation
    {
        public static bool OpenModOptions()
        {
            if (UIView.library == null)
            {
                return false;
            }

            OptionsMainPanel panel = UIView.library.ShowModal<OptionsMainPanel>("OptionsPanel");
            if (panel == null)
            {
                panel = UIView.library.Get<OptionsMainPanel>("OptionsPanel");
            }

            if (panel == null)
            {
                return false;
            }

            string title = Mod.OptionsTitle;
            GameReflection.TrySelectMod(panel, title);
            return true;
        }
    }
}
