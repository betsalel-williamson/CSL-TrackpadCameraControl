#if HAS_CITIES
using ColossalFramework.UI;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// The game window the player last pressed on. The game has no such notion of its own: its
    /// keyboard focus only moves when the pressed control can take it, and a press on a window
    /// with no such control leaves the focus wherever it was. So the mod records the press itself.
    /// </summary>
    public static class GameUiSelection
    {
        private const float FullScreenSlackPixels = 2f;

        private static UIComponent _selectedWindow;

        /// <summary>
        /// Dev game tests: when <see cref="TestHoverActive"/> is set, this stands in for the
        /// control under the pointer (null: the pointer is over the city). Players never set it.
        /// </summary>
        internal static UIComponent TestHovered;

        internal static bool TestHoverActive;

        /// <summary>Main thread, once per frame: a press on a window selects it, a press on the city selects none.</summary>
        public static void ProcessMouseDown()
        {
            if (
                !Input.GetMouseButtonDown(0)
                && !Input.GetMouseButtonDown(1)
                && !Input.GetMouseButtonDown(2)
            )
            {
                return;
            }

            SelectUnderPointer();
        }

        /// <summary>What a press does: selects the window under the pointer, or none.</summary>
        internal static void SelectUnderPointer()
        {
            _selectedWindow = WindowOf(InteractiveHovered());
        }

        /// <summary>True when the pointer is over the window the player last pressed on.</summary>
        public static bool IsPointerOverSelectedWindow()
        {
            UIComponent selected = _selectedWindow;
            if (selected == null || !selected.isVisible)
            {
                return false;
            }

            UIComponent walk = InteractiveHovered();
            while (walk != null)
            {
                if (walk == selected)
                {
                    return true;
                }

                walk = walk.parent;
            }

            return false;
        }

        /// <summary>Dev game tests: what is under the pointer and what is selected.</summary>
        internal static string DescribeForTests()
        {
            UIComponent raw = TestHoverActive ? TestHovered : UIInput.hoveredComponent;
            UIComponent selected = _selectedWindow;
            return "hovered="
                + (raw == null ? "none" : raw.name + " interactive=" + raw.isInteractive)
                + " window="
                + (
                    WindowOf(InteractiveHovered()) == null
                        ? "none"
                        : WindowOf(InteractiveHovered()).name
                )
                + " selected="
                + (selected == null ? "none" : selected.name + " visible=" + selected.isVisible)
                + " overSelected="
                + IsPointerOverSelectedWindow();
        }

        public static void Reset()
        {
            _selectedWindow = null;
        }

        /// <summary>The control under the pointer, as <see cref="UIView.IsInsideUI"/> counts it.</summary>
        private static UIComponent InteractiveHovered()
        {
            UIComponent hovered = TestHoverActive ? TestHovered : UIInput.hoveredComponent;
            return hovered != null && hovered.isInteractive ? hovered : null;
        }

        /// <summary>
        /// The outermost parent that does not fill the screen. The game keeps several windows
        /// (Economy, the info views) inside one screen-sized holder, which must not count as a
        /// window or a press on one of them would select them all.
        /// </summary>
        private static UIComponent WindowOf(UIComponent component)
        {
            if (component == null)
            {
                return null;
            }

            Vector2 screen = component.GetUIView().GetScreenResolution();
            UIComponent window = component;
            for (UIComponent walk = component; walk != null; walk = walk.parent)
            {
                if (!FillsScreen(walk, screen))
                {
                    window = walk;
                }
            }

            return window;
        }

        private static bool FillsScreen(UIComponent component, Vector2 screen)
        {
            return component.width >= screen.x - FullScreenSlackPixels
                && component.height >= screen.y - FullScreenSlackPixels;
        }
    }
}
#endif
