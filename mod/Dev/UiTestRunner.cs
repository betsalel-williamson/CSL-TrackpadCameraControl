using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using ColossalFramework.IO;
using ColossalFramework.UI;
using TrackpadCameraControl.Gestures;
using UnityEngine;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>
    /// Dev builds only. Runs a plain-text scenario inside the running game: it feeds gestures
    /// into the real pipeline, stands in for the pointer and a press, and checks what the camera
    /// and the game's windows did. <c>scripts/game-ui-test.sh</c> drops a scenario in
    /// <see cref="TriggerPath"/> and reads "uitest: PASS" or "uitest: FAIL" from the dev log.
    /// Steps: docs/developer/game-tests.md.
    /// </summary>
    internal sealed class UiTestRunner : MonoBehaviour
    {
        public const string TriggerName = "TrackpadCameraControl.uitest";

        private const float Epsilon = 0.0001f;

        internal static string TriggerPath
        {
            get { return Path.Combine(DataLocation.localApplicationData, TriggerName); }
        }

        private float _nextCheck;
        private bool _running;
        private long _logStart;
        private CameraSnapshot _remembered;
        private readonly Dictionary<string, Vector2> _scroll = new Dictionary<string, Vector2>();

        // The game's own camera input (edge scrolling from wherever the mouse is parked, keys)
        // would move the camera under a scenario. Its controller is switched off meanwhile; the
        // mod writes the camera's target itself, so its moves still show.
        private static CameraController _heldCamera;
        private static bool _heldCameraWasEnabled;

        public const string TestListName = "TrackpadCameraControlTestList";

        private static UIScrollablePanel _testList;

        /// <summary>A small scrolling list with more content than fits, to send the wheel to.</summary>
        private static void MakeTestList()
        {
            RemoveTestList();
            UIView view = UIView.GetAView();
            var list = (UIScrollablePanel)view.AddUIComponent(typeof(UIScrollablePanel));
            list.name = TestListName;
            list.size = new Vector2(200f, 100f);
            list.relativePosition = new Vector3(20f, 120f);
            list.clipChildren = true;
            list.scrollWheelDirection = UIOrientation.Vertical;
            list.scrollWheelAmount = 20;
            list.builtinKeyNavigation = true; // the game only wheel-scrolls a list with this on
            for (int i = 0; i < 12; i++)
            {
                UILabel row = list.AddUIComponent<UILabel>();
                row.text = "test row " + i;
                row.autoSize = false;
                row.size = new Vector2(200f, 30f);
                row.relativePosition = new Vector3(0f, i * 30f);
            }

            _testList = list;
        }

        private static void RemoveTestList()
        {
            if (_testList != null)
            {
                Destroy(_testList.gameObject);
            }

            _testList = null;
        }

        private static void HoldGameCamera()
        {
            CameraController controller = FindObjectOfType<CameraController>();
            if (controller == null)
            {
                return;
            }

            _heldCamera = controller;
            _heldCameraWasEnabled = controller.enabled;
            controller.enabled = false;
        }

        private static void ReleaseGameCamera()
        {
            if (_heldCamera != null)
            {
                _heldCamera.enabled = _heldCameraWasEnabled;
            }

            _heldCamera = null;
        }

        private struct CameraSnapshot
        {
            public float X;
            public float Z;
            public float Size;
            public float Turn;
            public float Tilt;
        }

        /// <summary>The game counts as focused while a scenario runs; the rest is the real thing.</summary>
        private sealed class FocusedContext : IGameUiContext
        {
            public bool IsMenuOrOptionsOpen()
            {
                return GameUiContext.Default.IsMenuOrOptionsOpen();
            }

            public bool IsPointerOverSelectedUi()
            {
                return GameUiContext.Default.IsPointerOverSelectedUi();
            }

            public bool IsGameFocused()
            {
                return true;
            }
        }

        private void Update()
        {
            if (_running || Time.unscaledTime < _nextCheck)
            {
                return;
            }

            _nextCheck = Time.unscaledTime + 1f;
            try
            {
                string trigger = TriggerPath;
                if (!File.Exists(trigger))
                {
                    return;
                }

                string script = File.ReadAllText(trigger);
                File.Delete(trigger);
                _running = true;
                StartCoroutine(Run(script));
            }
            catch (Exception ex)
            {
                ModLog.Warn("uitest: could not start: " + ex.Message);
                _running = false;
            }
        }

        private void OnDestroy()
        {
            Restore(default(CameraSnapshot), false);
        }

        private IEnumerator Run(string script)
        {
            string scenario = "scenario";
            string failure = null;
            var steps = new List<string>();
            var cleanup = new List<string>();
            List<string> target = steps;
            foreach (string raw in script.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                if (line == "cleanup:")
                {
                    target = cleanup;
                    continue;
                }

                if (line.StartsWith("name ", StringComparison.Ordinal))
                {
                    scenario = line.Substring(5);
                    continue;
                }

                target.Add(line);
            }

            _logStart = LogLength();
            _scroll.Clear();
            HoldGameCamera();
            yield return null;
            CameraSnapshot before = ReadCamera();
            bool haveCamera = !float.IsNaN(before.Size);
            _remembered = before;
            GesturePipeline.TestInject = new InjectGestureSource();
            InputGates.Context = new FocusedContext();
            GameUiSelection.Reset();

            for (int i = 0; i < steps.Count && failure == null; i++)
            {
                string[] error = { null };
                yield return StartCoroutine(Safe(steps[i], error));
                if (error[0] != null)
                {
                    failure = "step " + (i + 1) + " '" + steps[i] + "': " + error[0];
                }
                else
                {
                    ModLog.Info("uitest: ok " + steps[i]);
                }
            }

            foreach (string line in cleanup)
            {
                yield return StartCoroutine(Safe(line, new string[1]));
            }

            yield return new WaitForSeconds(0.2f);
            Restore(before, haveCamera);
            ModLog.Info(
                failure == null
                    ? "uitest: PASS " + scenario
                    : "uitest: FAIL " + scenario + " " + failure
            );
            _running = false;
        }

        /// <summary>Puts back everything a scenario may have changed, whatever happened.</summary>
        private static void Restore(CameraSnapshot camera, bool haveCamera)
        {
            try
            {
                GesturePipeline.TestInject = null;
                InputGates.Context = null;
                GameUiSelection.TestHoverActive = false;
                GameUiSelection.TestHovered = null;
                GameUiSelection.Reset();
                VanillaCameraSuppress.PreciseTrackpadScroll = false;
                ICameraController cam = Camera();
                if (haveCamera && cam != null)
                {
                    cam.ClearPendingAngleVelocity();
                    cam.ClearAngleVelocity(true, true);
                    cam.TargetX = camera.X;
                    cam.TargetZ = camera.Z;
                    cam.Size = camera.Size;
                    cam.AngleX = camera.Turn;
                    cam.AngleY = camera.Tilt;
                }

                ReleaseGameCamera();
                RemoveTestList();
            }
            catch (Exception ex)
            {
                ModLog.Warn("uitest: restore failed: " + ex.Message);
            }
        }

        // Runs one step; an exception fails the step, never the whole run (cleanup must still run).
        private IEnumerator Safe(string line, string[] error)
        {
            IEnumerator step = Step(line, error);
            while (true)
            {
                try
                {
                    if (!step.MoveNext())
                    {
                        yield break;
                    }
                }
                catch (Exception ex)
                {
                    error[0] = "threw " + ex.GetType().Name + ": " + ex.Message;
                    yield break;
                }

                yield return step.Current;
            }
        }

        private IEnumerator Step(string line, string[] error)
        {
            string[] w = line.Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries);
            string a = w.Length > 1 ? w[1] : null;
            string b = w.Length > 2 ? w[2] : null;
            string rest = line.Length > w[0].Length ? line.Substring(w[0].Length).Trim() : "";
            switch (w[0])
            {
                case "wait":
                {
                    float until = Time.unscaledTime + Number(a);
                    while (Time.unscaledTime < until)
                    {
                        yield return null;
                    }

                    break;
                }
                case "click":
                {
                    UIComponent c = Find(a);
                    if (c == null)
                    {
                        error[0] = "no visible control " + a;
                        yield break;
                    }

                    c.SimulateClick();
                    yield return null;
                    break;
                }
                case "expect-visible":
                    if (Find(a) == null)
                    {
                        error[0] = a + " is not shown";
                    }

                    break;
                case "expect-hidden":
                    if (Find(a) != null)
                    {
                        error[0] = a + " is shown";
                    }

                    break;
                case "expect-log":
                    if (LogSince(_logStart).IndexOf(rest, StringComparison.Ordinal) < 0)
                    {
                        error[0] = "the log since the scenario started does not have it";
                    }

                    break;
                case "expect-log-ever":
                    if (LogSince(0).IndexOf(rest, StringComparison.Ordinal) < 0)
                    {
                        error[0] = "the log since the build loaded does not have it";
                    }

                    break;
                case "expect-no-log-ever":
                    {
                        string found = LineWith(LogSince(0), rest);
                        if (found != null)
                        {
                            error[0] = "the log has it: " + found;
                        }
                    }

                    break;
                case "rearm":
                    // Takes the capture source down and brings it up again: every native
                    // resource it holds is released and acquired afresh (leak soak).
                    Mod.Runtime?.Pipeline?.ArmCapture();
                    break;
                case "rehearse-unsupported-platform":
                    UnsupportedPlatformAlert.Rehearse();
                    break;
                case "expect-enabled-copies":
                {
                    int copies = DuplicateCopyAlert.EnabledCopies();
                    if (copies != (int)Number(a))
                    {
                        error[0] = copies + " copies of the mod are switched on";
                    }

                    break;
                }
                case "capture":
                    Application.CaptureScreenshot(
                        Path.Combine(
                            DataLocation.localApplicationData,
                            "TrackpadCameraControl-uitest-" + a + ".png"
                        )
                    );
                    yield return new WaitForSeconds(0.5f);
                    break;
                case "relocate-any":
                {
                    // Picks up the first building in the city for relocation, as the
                    // Relocate button does.
                    Building[] all = BuildingManager.instance.m_buildings.m_buffer;
                    ushort id = 0;
                    for (ushort i = 1; i < all.Length && id == 0; i++)
                    {
                        if (
                            (all[i].m_flags & Building.Flags.Created) != 0
                            && all[i].Info != null
                            && all[i].Info.m_placementMode == BuildingInfo.PlacementMode.OnGround
                        )
                        {
                            id = i;
                        }
                    }

                    BuildingTool tool = ToolsModifierControl.SetTool<BuildingTool>();
                    if (id == 0 || tool == null)
                    {
                        error[0] = "no building to relocate";
                        break;
                    }

                    tool.m_prefab = null;
                    tool.m_relocate = id;
                    yield return new WaitForSeconds(1f);
                    break;
                }
                case "qa-report":
                    // The system part of the QA report, as the Copy button would give it.
                    foreach (string reportLine in QaClipboardReport.Format(true).Split('\n'))
                    {
                        ModLog.Info("qa: " + reportLine.TrimEnd());
                    }

                    break;
                case "tool-default":
                {
                    // Ends a relocation the way cancelling it does: the building tool keeps
                    // m_relocate after it is put away, and the game reads that as a relocation
                    // still under way.
                    BuildingTool placing = ToolsModifierControl.GetTool<BuildingTool>();
                    if (placing != null)
                    {
                        ModLog.Info("uitest: tool-default relocate was " + placing.m_relocate);
                        placing.m_relocate = 0;
                    }

                    ToolsModifierControl.SetTool<DefaultTool>();
                    break;
                }
                case "ghost-dump":
                case "ghost-remember":
                case "expect-ghost-turned":
                {
                    BuildingTool tool = ToolsModifierControl.GetCurrentTool<BuildingTool>();
                    if (tool == null)
                    {
                        error[0] = "the building tool is not active";
                        break;
                    }

                    if (w[0] == "expect-ghost-turned")
                    {
                        yield return new WaitForSeconds(1f);
                        float now = GameInternals.BuildingPlacement.DrawnAngle(tool);
                        if (!(Mathf.Abs(now - _ghostAngle) > 0.01f))
                        {
                            error[0] = "the ghost did not turn: " + _ghostAngle + " -> " + now;
                        }
                    }
                    else
                    {
                        _ghostAngle = GameInternals.BuildingPlacement.DrawnAngle(tool);
                    }

                    ModLog.Info("ghost: " + GameInternals.BuildingPlacement.Describe(tool));
                    break;
                }
                case "camera-remember":
                    _remembered = ReadCamera();
                    if (float.IsNaN(_remembered.Size))
                    {
                        error[0] = "no camera (is a city loaded?)";
                    }

                    break;
                case "expect-camera-moved":
                {
                    string why = null;
                    float until = Time.unscaledTime + 3f;
                    do
                    {
                        yield return null;
                        why = Moved(a ?? "any")
                            ? null
                            : "the camera did not move (" + (a ?? "any") + ")";
                    } while (why != null && Time.unscaledTime < until);
                    error[0] = why;
                    break;
                }
                case "expect-camera-still":
                {
                    float until = Time.unscaledTime + 1f;
                    while (Time.unscaledTime < until)
                    {
                        yield return null;
                    }

                    if (Moved("any"))
                    {
                        error[0] =
                            "the camera moved: "
                            + Describe(_remembered)
                            + " -> "
                            + Describe(ReadCamera());
                    }

                    break;
                }
                case "gesture":
                    if (!Gesture(a, b))
                    {
                        error[0] = "unknown gesture " + a;
                    }

                    yield return null;
                    break;
                case "hover":
                    if (a == "city")
                    {
                        GameUiSelection.TestHovered = null;
                    }
                    else
                    {
                        UIComponent c = Find(a);
                        if (c == null)
                        {
                            error[0] = "no visible control " + a;
                            yield break;
                        }

                        GameUiSelection.TestHovered = c;
                    }

                    GameUiSelection.TestHoverActive = true;
                    yield return null;
                    break;
                case "press":
                    GameUiSelection.SelectUnderPointer();
                    yield return null;
                    break;
                case "precise-scroll":
                    VanillaCameraSuppress.PreciseTrackpadScroll = a == "on";
                    break;
                case "scroll-remember":
                {
                    UIScrollablePanel panel = Find(a) as UIScrollablePanel;
                    if (panel == null)
                    {
                        error[0] = "no visible scrolling list " + a;
                        yield break;
                    }

                    _scroll[a] = panel.scrollPosition;
                    break;
                }
                case "wheel":
                {
                    UIComponent c = Find(a);
                    if (c == null)
                    {
                        error[0] = "no visible control " + a;
                        yield break;
                    }

                    if (!GameInternals.UiWheel.Send(c, Number(b)))
                    {
                        error[0] = "the game's wheel delivery was not found";
                    }

                    yield return null;
                    yield return null;
                    break;
                }
                case "expect-scroll-moved":
                case "expect-scroll-still":
                {
                    UIScrollablePanel panel = Find(a) as UIScrollablePanel;
                    Vector2 was;
                    if (panel == null || !_scroll.TryGetValue(a, out was))
                    {
                        error[0] = "no remembered scrolling list " + a;
                        yield break;
                    }

                    bool moved = (panel.scrollPosition - was).sqrMagnitude > Epsilon;
                    if (moved != (w[0] == "expect-scroll-moved"))
                    {
                        error[0] = "the list is at " + panel.scrollPosition + ", was " + was;
                    }

                    break;
                }
                case "test-list":
                    MakeTestList();
                    yield return null;
                    yield return null;
                    break;
                case "game-camera":
                    if (_heldCamera == null)
                    {
                        error[0] = "no camera (is a city loaded?)";
                        yield break;
                    }

                    _heldCamera.enabled = a == "on";
                    yield return null;
                    break;
                case "dump":
                    Dump();
                    break;
                case "dump-pointer":
                    ModLog.Info("uitest: dump pointer " + GameUiSelection.DescribeForTests());
                    break;
                case "expect-info-panel-opens":
                {
                    // Opens a purchased building's info panel the way a click on it does, and
                    // checks it stays open with the default tool still in hand.
                    Building[] all = BuildingManager.instance.m_buildings.m_buffer;
                    ushort id = 0;
                    for (ushort i = 1; i < all.Length && id == 0; i++)
                    {
                        if (
                            (all[i].m_flags & Building.Flags.Created) != 0
                            && all[i].Info != null
                            && all[i].Info.m_buildingAI is PlayerBuildingAI
                        )
                        {
                            id = i;
                        }
                    }

                    if (a != null)
                    {
                        id = (ushort)Number(a);
                    }

                    if (id == 0)
                    {
                        error[0] = "no purchased building in this city";
                        break;
                    }

                    InstanceID target = default(InstanceID);
                    target.Building = id;
                    DefaultTool.OpenWorldInfoPanel(target, all[id].m_position);
                    yield return new WaitForSeconds(1f);
                    ToolBase now = ToolsModifierControl.toolController.CurrentTool;
                    bool open = WorldInfoPanel.AnyWorldInfoPanelOpen();
                    BuildingTool placing = ToolsModifierControl.GetTool<BuildingTool>();
                    ModLog.Info(
                        "uitest: info panel for building "
                            + id
                            + " ("
                            + all[id].Info.name
                            + ") open="
                            + open
                            + " tool="
                            + now.GetType().Name
                            + " relocate="
                            + (placing != null ? placing.m_relocate : 0)
                    );
                    if (!open || !(now is DefaultTool))
                    {
                        error[0] =
                            "the info panel did not stay open (open="
                            + open
                            + ", tool="
                            + now.GetType().Name
                            + ")";
                    }

                    if (b != "stay")
                    {
                        WorldInfoPanel.HideAllWorldInfoPanels();
                    }

                    break;
                }
                case "relocate-via-panel":
                {
                    // Starts a relocation the way a player does: the info panel's own Relocate.
                    CityServiceWorldInfoPanel panel = UIView.library.Get<CityServiceWorldInfoPanel>(
                        typeof(CityServiceWorldInfoPanel).Name
                    );
                    if (panel == null || !panel.component.isVisible)
                    {
                        error[0] = "the city service info panel is not open";
                        break;
                    }

                    panel.OnRelocateBuilding();
                    yield return new WaitForSeconds(1f);
                    break;
                }
                case "dump-tool":
                {
                    // What a click on the city would go to, and whether the game thinks the
                    // pointer is over its UI.
                    ToolBase tool =
                        ToolsModifierControl.toolController != null
                            ? ToolsModifierControl.toolController.CurrentTool
                            : null;
                    BuildingTool placing = tool as BuildingTool;
                    UIComponent modal = UIView.GetModalComponent();
                    ModLog.Info(
                        "uitest: dump tool "
                            + (tool == null ? "none" : tool.GetType().Name)
                            + (placing == null ? "" : " relocate=" + placing.m_relocate)
                            + " insideUI="
                            + (
                                ToolsModifierControl.toolController != null
                                && ToolsModifierControl.toolController.IsInsideUI
                            )
                            + " modal="
                            + (modal == null ? "none" : modal.name)
                            + " infoMode="
                            + InfoManager.instance.CurrentMode
                    );
                    break;
                }
                default:
                    error[0] = "unknown step";
                    break;
            }
        }

        private static bool Gesture(string kind, string args)
        {
            string[] p = (args ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float first = p.Length > 0 ? Number(p[0]) : 0f;
            float second = p.Length > 1 ? Number(p[1]) : 0f;
            var frame = new GestureFrame
            {
                magic = GestureFrame.Magic,
                version = GestureFrame.Version,
                fingerCount = 2,
                phase = (int)GesturePhase.Changed,
            };
            switch (kind)
            {
                case "pan":
                    frame.centroidDeltaX = first;
                    frame.centroidDeltaY = second;
                    break;
                case "pinch":
                    frame.pinchScaleDelta = first;
                    break;
                case "twist":
                    frame.rotateDelta = first;
                    break;
                case "orbit":
                    frame.centroidDeltaX = first;
                    frame.centroidDeltaY = second;
                    frame.modifiers = (uint)GestureModifiers.Option;
                    break;
                default:
                    return false;
            }

            InjectGestureSource inject = GesturePipeline.TestInject;
            if (inject == null)
            {
                return false;
            }

            GestureFrame began = frame;
            began.phase = (int)GesturePhase.Began;
            inject.Enqueue(began);
            for (int i = 0; i < 5; i++)
            {
                inject.Enqueue(frame);
            }

            GestureFrame ended = frame;
            ended.phase = (int)GesturePhase.Ended;
            ended.fingerCount = 0;
            inject.Enqueue(ended);
            return true;
        }

        private float _ghostAngle;

        private bool Moved(string what)
        {
            CameraSnapshot now = ReadCamera();
            bool pan = Differs(now.X, _remembered.X) || Differs(now.Z, _remembered.Z);
            bool zoom = Differs(now.Size, _remembered.Size);
            bool turn = Differs(now.Turn, _remembered.Turn);
            bool tilt = Differs(now.Tilt, _remembered.Tilt);
            switch (what)
            {
                case "pan":
                    return pan;
                case "zoom":
                    return zoom;
                case "turn":
                    return turn;
                case "tilt":
                    return tilt;
                case "orbit":
                    return turn || tilt;
                default:
                    return pan || zoom || turn || tilt;
            }
        }

        private static bool Differs(float a, float b)
        {
            return Mathf.Abs(a - b) > Epsilon;
        }

        private static ICameraController Camera()
        {
            ModRuntime runtime = Mod.Runtime;
            return runtime == null || runtime.Pipeline == null ? null : runtime.Pipeline.Camera;
        }

        private static CameraSnapshot ReadCamera()
        {
            ICameraController cam = Camera();
            if (cam == null)
            {
                return new CameraSnapshot { Size = float.NaN };
            }

            return new CameraSnapshot
            {
                X = cam.TargetX,
                Z = cam.TargetZ,
                Size = cam.Size,
                Turn = cam.AngleX,
                Tilt = cam.AngleY,
            };
        }

        private static string Describe(CameraSnapshot c)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "x={0:0.###} z={1:0.###} size={2:0.###} turn={3:0.###} tilt={4:0.###}",
                c.X,
                c.Z,
                c.Size,
                c.Turn,
                c.Tilt
            );
        }

        private static float Number(string text)
        {
            return float.Parse(text, CultureInfo.InvariantCulture);
        }

        private static UIComponent Find(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            foreach (UIComponent c in FindObjectsOfType<UIComponent>())
            {
                if (c.name == name && Shown(c))
                {
                    return c;
                }
            }

            return null;
        }

        private static bool Shown(UIComponent c)
        {
            for (; c != null; c = c.parent)
            {
                if (!c.isVisibleSelf)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Logs the shown scrolling lists and their windows, for writing scenarios.</summary>
        private static void Dump()
        {
            foreach (UIComponent c in FindObjectsOfType<UIComponent>())
            {
                if (!(c is UIScrollablePanel) || !Shown(c))
                {
                    continue;
                }

                string path = c.name;
                for (UIComponent p = c.parent; p != null; p = p.parent)
                {
                    path = p.name + "/" + path;
                }

                ModLog.Info("uitest: dump list " + path + " interactive=" + c.isInteractive);
            }
        }

        private static long LogLength()
        {
            try
            {
                return new FileInfo(DevTools.LogPath).Length;
            }
            catch (Exception)
            {
                return 0; // no log yet: read from the start
            }
        }

        private static string LogSince(long start)
        {
            using (
                var stream = new FileStream(
                    DevTools.LogPath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite
                )
            )
            {
                stream.Seek(Math.Min(start, stream.Length), SeekOrigin.Begin);
                using (var reader = new StreamReader(stream))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        private static string LineWith(string log, string text)
        {
            foreach (string line in log.Split('\n'))
            {
                // The runner's own lines quote the text a step looks for.
                if (
                    line.IndexOf(text, StringComparison.Ordinal) >= 0
                    && line.IndexOf("uitest:", StringComparison.Ordinal) < 0
                )
                {
                    return line.Trim();
                }
            }

            return null;
        }
    }
}
