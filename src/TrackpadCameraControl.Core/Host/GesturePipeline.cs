using System;
using System.Runtime.CompilerServices;
using TrackpadCameraControl.Gestures;

namespace TrackpadCameraControl.Rewrite
{
    /// <summary>Poll gesture source and apply camera ops. Safe to call every simulation frame.</summary>
    public sealed class GesturePipeline
    {
        private readonly ModSettings _settings;
        private readonly ICameraController _camera;
        private readonly ISelectionContext _selection;
        private readonly GestureSession _session = new GestureSession();
        private IGestureSource _source;
        private int _reconnectCooldown;
        private bool _loggedUnsupportedCapture;
        private bool _diagnosticsSynced;

        public GesturePipeline(ModSettings settings, IGestureSource source)
            : this(settings, source, GameServices.CreateCamera(), GameServices.SelectionOrNone) { }

        public GesturePipeline(
            ModSettings settings,
            IGestureSource source,
            ICameraController camera
        )
            : this(settings, source, camera, GameServices.SelectionOrNone) { }

        public GesturePipeline(
            ModSettings settings,
            IGestureSource source,
            ICameraController camera,
            ISelectionContext selection
        )
        {
            _settings = settings ?? new ModSettings();
            _source = source ?? CreateDefaultCaptureSource();
            _camera = camera ?? GameServices.CreateCamera();
            _selection = selection ?? GameServices.SelectionOrNone;
        }

        /// <summary>
        /// Dev game tests: frames queued here are processed as if the trackpad had sent them,
        /// alongside the real source. Null (the default) for players.
        /// </summary>
        internal static InjectGestureSource TestInject;

        public IGestureSource Source => _source;

        public ICameraController Camera => _camera;

        public ISelectionContext Selection => _selection;

        public bool IsConnected => _source != null && _source.IsConnected;

        public void SetSource(IGestureSource source)
        {
            _diagnosticsSynced = false;
            if (_source != null)
            {
                _source.Disconnect();
            }

            _source = source ?? CreateDefaultCaptureSource();
        }

        public void Tick()
        {
            if (_settings == null)
            {
                return;
            }

            SyncDiagnostics();

            if (_source is InjectGestureSource inject)
            {
                E2eInjectFileProtocol.Poll(inject, _camera);
            }

            InputGates.SyncFrameState();
            if (InputGates.ShouldBlockAllCameraInput())
            {
                InputGates.DisarmTransientCameraState(_camera);
                _session.Reset();
            }

            InjectGestureSource test = TestInject;
            bool sourceReady = EnsureSourceConnected();
            if (!sourceReady && test == null)
            {
                return;
            }

            bool skipApply = InputGates.ShouldSkipModCamera(_settings);

            int safety = 32;
            bool applied = false;
            while (safety-- > 0 && TryNextFrame(sourceReady, test, out GestureFrame frame))
            {
                frame = GameServices.Enrich(frame);

                CameraOp ops = _session.Process(frame, _settings);
                if (ops == CameraOp.None)
                {
                    continue;
                }

                if (skipApply)
                {
                    continue;
                }

                FeelMath.Apply(
                    ops,
                    frame.centroidDeltaX,
                    frame.centroidDeltaY,
                    frame.pinchScaleDelta,
                    frame.rotateDelta,
                    _settings,
                    _camera,
                    _selection
                );
                applied = true;
            }

            if (applied && _source is InjectGestureSource)
            {
                E2eInjectFileProtocol.WriteResult(_camera);
            }
        }

        private bool EnsureSourceConnected()
        {
            if (_source.IsConnected)
            {
                return true;
            }

            if (_source is NoopGestureSource)
            {
                return false;
            }

            if (_reconnectCooldown > 0)
            {
                _reconnectCooldown--;
                return false;
            }

            _source.Connect();
            if (!_source.IsConnected)
            {
                _reconnectCooldown = 60;
                return false;
            }

            return true;
        }

        private bool TryNextFrame(
            bool sourceReady,
            InjectGestureSource test,
            out GestureFrame frame
        )
        {
            if (sourceReady && _source.TryDequeue(out frame))
            {
                return true;
            }

            if (test != null && test.TryDequeue(out frame))
            {
                return true;
            }

            frame = default(GestureFrame);
            return false;
        }

        // Detailed logging follows the player's switch (always on in a dev build). Checked each
        // tick so the switch takes effect at once; it costs one comparison when nothing changed.
        private void SyncDiagnostics()
        {
            bool want = BuildIdentity.IsDevBuild || _settings.DiagnosticLogging;
            if (want == ModLog.Diagnostics && _diagnosticsSynced)
            {
                return;
            }

            ModLog.Diagnostics = want;
            _diagnosticsSynced = true;
            IDiagnosticSource diagnostic = _source as IDiagnosticSource;
            if (diagnostic != null)
            {
                diagnostic.Verbose = want;
            }
        }

        /// <summary>
        /// Once per rendered frame, on the game's main thread: lets a source that collects its
        /// gestures on demand do so. Does not touch the camera.
        /// </summary>
        public void OnFrame()
        {
            IFramePumpedSource pumped = _source as IFramePumpedSource;
            if (pumped != null)
            {
                pumped.OnFrame();
            }
        }

        public void Shutdown()
        {
            if (_source != null)
            {
                _source.Disconnect();
            }
        }

        public void ArmCapture()
        {
            if (_source == null || _source is NoopGestureSource)
            {
                return;
            }

            try
            {
                _source.Disconnect();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("GesturePipeline.ArmCapture", ex);
            }

            _reconnectCooldown = 0;
            try
            {
                _source.Connect();
            }
            catch (Exception ex)
            {
                ModLog.WarnOnce("GesturePipeline.ArmCapture#2", ex);
            }

            ModLog.Info("gestures armed");
        }

        /// <summary>
        /// True when this process can attempt AppKit capture.
        /// Do not use <c>File.Exists</c> on the AppKit binary — on modern macOS it lives in the
        /// dyld shared cache and the path is a broken symlink (probe returns false on Mac).
        /// </summary>
        public static bool IsAppKitAvailable()
        {
            return HostPlatform.IsMac;
        }

        /// <summary>Whether this platform has a capture source at all.</summary>
        public static bool IsCaptureSupported()
        {
            return HostPlatform.IsMac || HostPlatform.IsWindows;
        }

        /// <summary>The capture source's name for the log.</summary>
        internal static string CaptureName()
        {
            if (HostPlatform.IsMac)
            {
                return "AppKit";
            }

            return HostPlatform.IsWindows ? "DirectManipulation" : "noop";
        }

        internal static IGestureSource CreateDefaultCaptureSource()
        {
            if (HostPlatform.IsWindows)
            {
                return CreateWindowsCaptureSource();
            }

            if (HostPlatform.IsMac)
            {
                return CreateAppleCaptureSource();
            }

            return new NoopGestureSource();
        }

        // One method per platform, never inlined: a platform's source type is first touched
        // when its own method runs, so the game on one system never loads the other's.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IGestureSource CreateWindowsCaptureSource()
        {
            var windows = new WindowsGestureSource();
            windows.ShouldCapture = InputGates.ShouldCaptureGestures;
            windows.PreciseScrollChanged = precise =>
            {
                VanillaCameraSuppress.PreciseTrackpadScroll = precise;
            };
            windows.Log = line => ModLog.Info("capture: " + line);
            return windows;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IGestureSource CreateAppleCaptureSource()
        {
            var apple = new AppleGestureSource();
            apple.ShouldCapture = InputGates.ShouldCaptureGestures;
            apple.PreciseScrollChanged = precise =>
            {
                VanillaCameraSuppress.PreciseTrackpadScroll = precise;
            };
            return apple;
        }

        internal static IGestureSource CreateFailSoftCaptureSource()
        {
            return new NoopGestureSource();
        }

        internal void LogUnsupportedCaptureOnce()
        {
            if (_loggedUnsupportedCapture)
            {
                return;
            }

            _loggedUnsupportedCapture = true;
            ModLog.Info(
                "capture unsupported — gestures no-op (no trackpad capture on this platform)"
            );
        }
    }
}
