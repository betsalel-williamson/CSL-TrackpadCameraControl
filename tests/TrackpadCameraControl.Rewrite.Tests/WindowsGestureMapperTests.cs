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
        public void Pinch_ReportsScaleChangeAsFractionOfSpread_AndIgnoresOffset()
        {
            WindowsGestureMapper mapper = Started();

            Assert.True(mapper.OnTransform(1.1f, -50f, -50f, 0, out GestureFrame first));
            Assert.Equal((int)GesturePhase.Began, first.phase);
            Assert.Equal(0.1f, first.pinchScaleDelta, 4);
            Assert.Equal(0f, first.centroidDeltaX);
            Assert.Equal(0f, first.centroidDeltaY);

            Assert.True(mapper.OnTransform(0.99f, 5f, 5f, 0, out GestureFrame second));
            Assert.Equal(-0.1f, second.pinchScaleDelta, 4);
            Assert.Equal(0f, second.centroidDeltaX);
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
