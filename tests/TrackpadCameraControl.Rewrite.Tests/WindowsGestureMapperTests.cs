using TrackpadCameraControl.Gestures;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    public class WindowsGestureMapperTests
    {
        private const int Enabled = 1;
        private const int Running = WindowsGestureMapper.StatusRunning;
        private const int Inertia = WindowsGestureMapper.StatusInertia;
        private const int Ready = WindowsGestureMapper.StatusReady;

        private static WindowsGestureMapper Started()
        {
            var mapper = new WindowsGestureMapper();
            Assert.False(mapper.OnStatus(Running, Ready, 0, out _));
            return mapper;
        }

        [Fact]
        public void Pan_ReportsOffsetChangeAsScroll_BeganThenChanged()
        {
            WindowsGestureMapper mapper = Started();

            Assert.True(mapper.OnTransform(1f, 3f, 0f, 0, out GestureFrame first));
            Assert.Equal((int)GesturePhase.Began, first.phase);
            Assert.Equal(2, first.fingerCount);
            Assert.Equal(3f, first.centroidDeltaX);
            Assert.Equal(0f, first.pinchScaleDelta);

            Assert.True(mapper.OnTransform(1f, 10f, -4f, 0, out GestureFrame second));
            Assert.Equal((int)GesturePhase.Changed, second.phase);
            Assert.Equal(7f, second.centroidDeltaX);
            Assert.Equal(-4f, second.centroidDeltaY);
            Assert.True(second.IsValid);
        }

        [Fact]
        public void Pinch_ReportsSpreadChange_AndIgnoresOffset()
        {
            WindowsGestureMapper mapper = Started();

            Assert.True(mapper.OnTransform(1.1f, -50f, -50f, 0, out GestureFrame first));
            Assert.Equal((int)GesturePhase.Began, first.phase);
            Assert.Equal(0.0953f, first.pinchScaleDelta, 4);
            Assert.Equal(0f, first.centroidDeltaX);
            Assert.Equal(0f, first.centroidDeltaY);

            Assert.True(mapper.OnTransform(0.99f, 5f, 5f, 0, out GestureFrame second));
            Assert.Equal(-0.1054f, second.pinchScaleDelta, 4);
            Assert.Equal(0f, second.centroidDeltaX);
        }

        [Fact]
        public void Pinch_InAndOutByTheSameFingerTravel_ZoomByTheSameAmount()
        {
            WindowsGestureMapper zoomIn = Started();
            Assert.True(zoomIn.OnTransform(2f, 0f, 0f, 0, out GestureFrame doubled));

            WindowsGestureMapper zoomOut = Started();
            Assert.True(zoomOut.OnTransform(0.5f, 0f, 0f, 0, out GestureFrame halved));

            Assert.Equal(doubled.pinchScaleDelta, -halved.pinchScaleDelta, 5);
        }

        [Fact]
        public void Pinch_IsHeldUntilItIsClear()
        {
            WindowsGestureMapper mapper = Started();
            Assert.False(mapper.OnTransform(1.01f, 0f, 0f, 0, out _));
            Assert.True(mapper.OnTransform(1.05f, 0f, 0f, 0, out GestureFrame frame));
            Assert.Equal((int)GesturePhase.Began, frame.phase);
        }

        [Fact]
        public void Pan_RestingFingersWobble_MovesNothing_ButASlowDragAddsUp()
        {
            WindowsGestureMapper mapper = Started();
            float x = 0f;
            foreach (float wobble in new[] { 0.3f, -0.2f, 0.1f, -0.4f, 0.2f, -0.1f, 0.3f, -0.2f })
            {
                x += wobble;
                Assert.False(mapper.OnTransform(1f, x, 0f, 0, out _));
            }

            // A slow drag still gets going, a little after it starts.
            WindowsGestureMapper slow = Started();
            float drag = 0f;
            GestureFrame moved = default(GestureFrame);
            int updates = 0;
            while (updates < 40 && !slow.OnTransform(1f, drag += 0.4f, 0f, 0, out moved))
            {
                updates++;
            }

            Assert.InRange(updates, 3, 10);
            Assert.True(moved.centroidDeltaX >= PanRestFilter.StartPixels);
        }

        [Fact]
        public void Ready_EndsTheGesture_OnlyIfItEmittedAnything()
        {
            WindowsGestureMapper quiet = Started();
            Assert.False(quiet.OnStatus(Ready, Running, 0, out _));

            WindowsGestureMapper mapper = Started();
            Assert.True(mapper.OnTransform(1f, 5f, 0f, 0, out _));
            Assert.True(mapper.OnStatus(Ready, Running, 0, out GestureFrame end));
            Assert.Equal((int)GesturePhase.Ended, end.phase);
            Assert.Equal(0, end.fingerCount);
            Assert.False(mapper.IsActive);
        }

        [Fact]
        public void Inertia_KeepsPanning_ButStopsPinching()
        {
            WindowsGestureMapper pan = Started();
            Assert.True(pan.OnTransform(1f, 5f, 0f, 0, out _));
            Assert.False(pan.OnStatus(Inertia, Running, 0, out _));
            Assert.True(pan.OnTransform(1f, 9f, 0f, 0, out GestureFrame coast));
            Assert.Equal(4f, coast.centroidDeltaX);

            WindowsGestureMapper pinch = Started();
            Assert.True(pinch.OnTransform(1.2f, 0f, 0f, 0, out _));
            Assert.False(pinch.OnStatus(Inertia, Running, 0, out _));
            Assert.False(pinch.OnTransform(1.3f, 0f, 0f, 0, out _));
        }

        [Fact]
        public void TransformOutsideAGesture_IsTheViewportReset_AndEmitsNothing()
        {
            var mapper = new WindowsGestureMapper();
            Assert.False(mapper.OnTransform(1f, 120f, 40f, 0, out _));
            Assert.False(mapper.OnStatus(Ready, Enabled, 0, out _));

            // The next gesture measures from where the reset left the transform.
            Assert.False(mapper.OnStatus(Running, Ready, 0, out _));
            Assert.False(mapper.OnTransform(1f, 0f, 0f, 0, out _));
            Assert.True(mapper.OnTransform(1f, 2f, 0f, 0, out GestureFrame frame));
            Assert.Equal(2f, frame.centroidDeltaX);
        }

        [Fact]
        public void Pan_FingersThatStop_GoBackToRest_SoWobbleAfterAFastPanMovesNothing()
        {
            WindowsGestureMapper mapper = Started();
            Assert.True(mapper.OnTransform(1f, 120f, 0f, 0, out _));
            Assert.True(mapper.OnTransform(1f, 260f, 0f, 0, out _));

            float x = 260f;
            int passed = 0;
            float[] wobble = { 0.1f, -0.2f, 0.15f, 0.1f, -0.1f, 0.2f, 0.1f, 0.15f, -0.1f, 0.2f };
            for (int i = 0; i < 200; i++)
            {
                x += wobble[i % wobble.Length];
                if (mapper.OnTransform(1f, x, 0f, 0, out _) && i >= 6)
                {
                    passed++;
                }
            }

            // The fingers drifted 12 pixels in all, a fraction of a pixel at a time.
            Assert.Equal(0, passed);
        }

        [Fact]
        public void Smoothing_ReleasesAStepOverSeveralTicks_AndLosesNothing()
        {
            WindowsGestureMapper mapper = Started();
            mapper.Smoothing = 0.5f;

            Assert.False(mapper.OnTransform(1f, 100f, 0f, 0, out _));
            Assert.True(mapper.OnTick(0, out GestureFrame first));
            Assert.Equal((int)GesturePhase.Began, first.phase);
            Assert.Equal(50f, first.centroidDeltaX, 3);
            Assert.True(mapper.OnTick(0, out GestureFrame second));
            Assert.Equal(25f, second.centroidDeltaX, 3);

            float total = first.centroidDeltaX + second.centroidDeltaX;
            Assert.True(mapper.Flush(0, out GestureFrame rest));
            total += rest.centroidDeltaX;
            Assert.Equal(100f, total, 3);
            Assert.False(mapper.OnTick(0, out _));

            Assert.True(mapper.OnStatus(Ready, Running, 0, out GestureFrame end));
            Assert.Equal((int)GesturePhase.Ended, end.phase);
        }

        [Fact]
        public void Lift_ShiftAfterAHold_IsDropped_ButASmallMoveThatGoesOnIsKept()
        {
            // Pan, hold still, then the fingers shift two pixels as they lift.
            WindowsGestureMapper lift = Started();
            lift.Smoothing = 0.5f;
            lift.OnTransform(1f, 200f, 0f, 0, out _);
            Assert.True(lift.Flush(0, out _));
            for (int i = 0; i < 8; i++)
            {
                lift.OnTransform(1f, 200f, 0f, 0, out _);
            }

            lift.OnTransform(1f, 198.1f, -0.7f, 0, out _);
            Assert.False(lift.OnTick(0, out _));
            Assert.False(lift.Flush(0, out _));

            // The same small start, but the fingers keep going: it was a pan after all.
            WindowsGestureMapper slow = Started();
            slow.Smoothing = 0.5f;
            slow.OnTransform(1f, -2.1f, 0f, 0, out _);
            Assert.False(slow.OnTick(0, out _));
            slow.OnTransform(1f, -4f, 0f, 0, out _);
            slow.OnTransform(1f, -6f, 0f, 0, out _);
            Assert.True(slow.OnTick(0, out GestureFrame frame));
            Assert.Equal(-3f, frame.centroidDeltaX, 3);
        }

        [Fact]
        public void Smoothing_AppliesToPinchToo()
        {
            WindowsGestureMapper mapper = Started();
            mapper.Smoothing = 0.5f;
            Assert.False(mapper.OnTransform(2f, 0f, 0f, 0, out _));
            Assert.True(mapper.OnTick(0, out GestureFrame half));
            Assert.Equal(0.3466f, half.pinchScaleDelta, 3);
            Assert.Equal(0f, half.centroidDeltaX);
        }

        [Fact]
        public void Twist_IsHeldBackUntilItIsClear_ThenReportedCounterClockwisePositive()
        {
            WindowsGestureMapper mapper = Started();
            mapper.OnRotationBegan();

            Assert.False(mapper.OnRotation(0.05f, 0, out _));
            Assert.False(mapper.OnRotation(0.05f, 0, out _));
            Assert.True(mapper.OnRotation(0.05f, 0, out GestureFrame first));
            Assert.Equal((int)GesturePhase.Began, first.phase);
            Assert.Equal(2, first.fingerCount);
            // 0.05 rad clockwise is about -2.865 degrees the way AppKit counts.
            Assert.Equal(-2.8648f, first.rotateDelta, 3);
            Assert.Equal(0f, first.pinchScaleDelta);

            Assert.True(mapper.OnRotation(-0.01f, 0, out GestureFrame back));
            Assert.Equal((int)GesturePhase.Changed, back.phase);
            Assert.True(back.rotateDelta > 0f);
        }

        [Fact]
        public void Twist_IsIgnoredOnceWindowsCallsTheGestureAPan_AndWhileCoasting()
        {
            WindowsGestureMapper pan = Started();
            pan.OnRotationBegan();
            Assert.True(pan.OnTransform(1f, 30f, 0f, 0, out _));
            Assert.False(pan.OnRotation(0.5f, 0, out _));

            WindowsGestureMapper coast = Started();
            coast.OnRotationBegan();
            Assert.False(coast.OnStatus(Inertia, Running, 0, out _));
            Assert.False(coast.OnRotation(0.5f, 0, out _));
        }

        [Fact]
        public void Twist_OwnsTheGesture_SoAPinchDuringItDoesNotZoom()
        {
            WindowsGestureMapper mapper = Started();
            mapper.OnRotationBegan();
            Assert.True(mapper.OnRotation(0.3f, 0, out GestureFrame twist));
            Assert.Equal((int)GesturePhase.Began, twist.phase);

            Assert.False(mapper.OnTransform(1.5f, 0f, 0f, 0, out _));
            Assert.False(mapper.OnTransform(1.5f, 40f, 0f, 0, out _));
            Assert.True(mapper.OnRotation(0.1f, 0, out _));
        }

        [Fact]
        public void Pinch_OwnsTheGesture_SoTurningDuringItDoesNotRotate()
        {
            WindowsGestureMapper mapper = Started();
            mapper.OnRotationBegan();
            Assert.False(mapper.OnRotation(0.05f, 0, out _));
            Assert.True(mapper.OnTransform(1.2f, 0f, 0f, 0, out _));

            // However far the hand turns after that.
            Assert.False(mapper.OnRotation(1.5f, 0, out _));
            Assert.True(mapper.OnTransform(1.4f, 0f, 0f, 0, out GestureFrame pinch));
            Assert.True(pinch.pinchScaleDelta > 0f);
        }

        [Fact]
        public void Pinch_WhoseZoomWindowsReportsLate_IsNotTakenForATwist()
        {
            // The hand turns 0.18 rad, past where a twist would be clear, while spreading by a
            // quarter. Direct Manipulation has
            // reported no zoom yet; the recogniser reports turn and spread together.
            WindowsGestureMapper mapper = Started();
            mapper.OnRotationBegan();
            Assert.False(mapper.OnManipulation(0.08f, 1.12f, 0, out _));
            Assert.False(mapper.OnManipulation(0.08f, 1.12f, 0, out _));
            Assert.False(mapper.OnManipulation(0.02f, 1f, 0, out _));

            // The zoom, once Windows reports it, goes through.
            Assert.True(mapper.OnTransform(1.3f, 0f, 0f, 0, out GestureFrame pinch));
            Assert.True(pinch.pinchScaleDelta > 0f);
        }

        [Fact]
        public void Pan_WhoseFingersDriftApart_StaysAPan()
        {
            WindowsGestureMapper mapper = Started();
            mapper.OnRotationBegan();
            Assert.False(mapper.OnManipulation(0.01f, 1.06f, 0, out _));
            Assert.True(mapper.OnTransform(1f, 30f, 0f, 0, out GestureFrame pan));
            Assert.Equal(30f, pan.centroidDeltaX);
        }

        [Fact]
        public void Twist_WithNoSpread_StillTakesTheGesture()
        {
            WindowsGestureMapper mapper = Started();
            mapper.OnRotationBegan();
            Assert.False(mapper.OnManipulation(0.1f, 1.005f, 0, out _));
            Assert.True(mapper.OnManipulation(0.1f, 0.998f, 0, out GestureFrame twist));
            Assert.True(twist.rotateDelta < 0f);
        }

        [Fact]
        public void WhicheverOutweighsTheOther_TakesTheGesture()
        {
            // Turned 0.12 rad, short of a clear twist, while spreading by 0.095 of the spread:
            // neither has it yet. Turning on to 0.22 rad makes it a twist.
            WindowsGestureMapper twist = Started();
            twist.OnRotationBegan();
            Assert.False(twist.OnRotation(0.12f, 0, out _));
            Assert.False(twist.OnTransform(1.1f, 0f, 0f, 0, out _));
            Assert.True(twist.OnRotation(0.1f, 0, out _));

            // A pan that Windows then reports as spreading can still become a twist.
            WindowsGestureMapper late = Started();
            late.OnRotationBegan();
            Assert.True(late.OnTransform(1f, 5f, 0f, 0, out _));
            Assert.False(late.OnRotation(0.3f, 0, out _));
            Assert.False(late.OnTransform(1.02f, 5f, 0f, 0, out _));
            Assert.True(late.OnRotation(0.05f, 0, out _));
        }

        [Fact]
        public void Twist_AloneEndsWhenTheFingersLift_ButDirectManipulationEndsItsOwn()
        {
            var alone = new WindowsGestureMapper();
            alone.OnRotationBegan();
            Assert.True(alone.OnRotation(0.3f, 0, out _));
            Assert.True(alone.OnRotationEnded(0, out GestureFrame end));
            Assert.Equal((int)GesturePhase.Ended, end.phase);
            Assert.Equal(0, end.fingerCount);

            WindowsGestureMapper both = Started();
            both.OnRotationBegan();
            Assert.True(both.OnRotation(0.3f, 0, out _));
            Assert.False(both.OnRotationEnded(0, out _));
            Assert.True(both.OnStatus(Ready, Running, 0, out GestureFrame ready));
            Assert.Equal((int)GesturePhase.Ended, ready.phase);
        }

        [Fact]
        public void Modifiers_AndUnchangedTransform_AndBadScale()
        {
            WindowsGestureMapper mapper = Started();
            Assert.False(mapper.OnTransform(1f, 0f, 0f, 0, out _));
            Assert.False(mapper.OnTransform(0f, 4f, 0f, 0, out _));
            Assert.True(
                mapper.OnTransform(
                    1f,
                    4f,
                    0f,
                    (uint)GestureModifiers.Option,
                    out GestureFrame frame
                )
            );
            Assert.Equal((uint)GestureModifiers.Option, frame.modifiers);
        }
    }
}
