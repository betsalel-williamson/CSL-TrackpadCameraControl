using System;
#if HAS_CITIES
using ColossalFramework.UI;
#endif

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>Open Cities Options focused on this mod's settings category when possible.</summary>
    internal static class OptionsPanelNavigation
    {
#if HAS_CITIES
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
            TrySelectMod(panel, title);
            return true;
        }
#endif

        internal static bool TrySelectMod(object panel, string modName)
        {
            if (panel == null || string.IsNullOrEmpty(modName))
            {
                return false;
            }

            try
            {
                return GameInternals.OptionsPanel.SelectMod(panel, modName);
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("OptionsPanelNavigation.TrySelectMod", ex);
                return false;
            }
        }
    }
}
