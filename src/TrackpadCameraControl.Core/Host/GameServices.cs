using System;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// What this library needs from the game. The mod fills these in when it loads
    /// (<c>GameWiring.Install</c>); the library itself has no game reference. Left empty, as in
    /// unit tests, each one falls back to a stand-in that does nothing.
    /// </summary>
    public static class GameServices
    {
        /// <summary>Makes the adapter that moves the game's camera.</summary>
        public static Func<ICameraController> NewCamera;

        public static ISelectionContext Selection;

        public static IGameUiContext UiContext;

        /// <summary>Adds the keyboard modifiers the game sees to a frame.</summary>
        public static Func<GestureFrame, GestureFrame> EnrichModifiers;

        /// <summary>The game's key bindings for each camera move, as display text.</summary>
        public static Func<string> ZoomKeys;

        public static Func<string> PanKeys;

        public static Func<string> RotateKeys;

        public static Func<string> OrbitKeys;

        public static Func<string> UnityVersion;

        public static Func<string> OperatingSystem;

        public static Func<string> DeviceModel;

        /// <summary>The Debug panel's game-side window.</summary>
        public static Action DebugPanelEnsureBuilt;

        public static Action DebugPanelApplyVisibility;

        public static Action DebugPanelDestroy;

        public static Action DebugPanelSettingsChanged;

        internal static ICameraController CreateCamera()
        {
            Func<ICameraController> make = NewCamera;
            return make != null ? make() : new NoGameCamera();
        }

        internal static ISelectionContext SelectionOrNone
        {
            get { return Selection ?? NoGame.Instance; }
        }

        internal static IGameUiContext UiContextOrNone
        {
            get { return UiContext ?? NoGame.Instance; }
        }

        internal static GestureFrame Enrich(GestureFrame frame)
        {
            Func<GestureFrame, GestureFrame> enrich = EnrichModifiers;
            return enrich != null ? enrich(frame) : frame;
        }

        internal static string Text(Func<string> source)
        {
            return source != null ? source() : null;
        }

        internal static void Run(Action action)
        {
            if (action != null)
            {
                action();
            }
        }

        /// <summary>Forgets everything the mod installed. For tests.</summary>
        internal static void Clear()
        {
            NewCamera = null;
            Selection = null;
            UiContext = null;
            EnrichModifiers = null;
            ZoomKeys = null;
            PanKeys = null;
            RotateKeys = null;
            OrbitKeys = null;
            UnityVersion = null;
            OperatingSystem = null;
            DeviceModel = null;
            DebugPanelEnsureBuilt = null;
            DebugPanelApplyVisibility = null;
            DebugPanelDestroy = null;
            DebugPanelSettingsChanged = null;
        }

        private sealed class NoGame : ISelectionContext, IGameUiContext
        {
            internal static readonly NoGame Instance = new NoGame();

            public bool TryGetSelectedWorldPosition(out float x, out float y, out float z)
            {
                x = 0f;
                y = 0f;
                z = 0f;
                return false;
            }

            public bool TryApplyObjectYawDelta(float deltaDegrees)
            {
                return false;
            }

            public bool IsMenuOrOptionsOpen()
            {
                return false;
            }

            public bool IsPointerOverSelectedUi()
            {
                return false;
            }

            public bool IsGameFocused()
            {
                return true;
            }
        }

        /// <summary>A camera that is not there: reads are NaN, writes are dropped.</summary>
        private sealed class NoGameCamera : ICameraController
        {
            public float Size
            {
                get { return float.NaN; }
                set { }
            }

            public float TargetX
            {
                get { return float.NaN; }
                set { }
            }

            public float TargetY
            {
                get { return float.NaN; }
                set { }
            }

            public float TargetZ
            {
                get { return float.NaN; }
                set { }
            }

            public float AngleX
            {
                get { return float.NaN; }
                set { }
            }

            public float AngleY
            {
                get { return float.NaN; }
                set { }
            }

            public void ClampPanTarget(ref float x, ref float z) { }

            public void AddAngleVelocity(float yawDelta, float pitchDelta) { }

            public void FlushPendingAngleVelocity(float deltaTimeSeconds) { }

            public void ClearPendingAngleVelocity() { }

            public void ClearAngleVelocity(bool yaw, bool pitch) { }
        }
    }
}
