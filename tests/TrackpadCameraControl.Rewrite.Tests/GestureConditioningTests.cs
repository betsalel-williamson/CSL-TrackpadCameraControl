using TrackpadCameraControl.Gestures;
using Xunit;

namespace TrackpadCameraControl.Rewrite.Tests
{
    public class GestureConditioningTests
    {
        [Fact]
        public void PanRestFilter_WobbleNeverStarts_AClearMoveDoes()
        {
            var rest = new PanRestFilter();
            float[] wobble = { 0.3f, -0.2f, 0.25f, -0.3f, 0.2f, -0.15f };
            for (int i = 0; i < 300; i++)
            {
                float dx = wobble[i % wobble.Length];
                float dy = -dx;
                Assert.False(rest.Accept(ref dx, ref dy, false, false, out _));
            }

            float x = 5f;
            float y = 0f;
            Assert.True(rest.Accept(ref x, ref y, false, false, out _));
            Assert.True(x >= PanRestFilter.StartPixels);
        }

        [Fact]
        public void PanRestFilter_ASmallStartIsUnsure_UntilTheFingersKeepMoving()
        {
            var rest = new PanRestFilter();
            float dx = 2.5f;
            float dy = 0f;
            Assert.True(rest.Accept(ref dx, ref dy, false, true, out _));
            Assert.True(rest.Unsure);

            dx = 2f;
            rest.Accept(ref dx, ref dy, false, true, out _);
            dx = 2f;
            rest.Accept(ref dx, ref dy, false, true, out _);
            Assert.False(rest.Unsure);

            // A big start is sure at once; so is any start when the caller cannot hold it back.
            var big = new PanRestFilter();
            dx = 40f;
            Assert.True(big.Accept(ref dx, ref dy, false, true, out _));
            Assert.False(big.Unsure);

            var cannotHold = new PanRestFilter();
            dx = 2.5f;
            Assert.True(cannotHold.Accept(ref dx, ref dy, false, false, out _));
            Assert.False(cannotHold.Unsure);
        }

        [Fact]
        public void PanRestFilter_LiftWhileUnsure_IsReportedOnce()
        {
            var rest = new PanRestFilter();
            float dx = 2.5f;
            float dy = 0f;
            rest.Accept(ref dx, ref dy, false, true, out _);
            Assert.True(rest.LiftedWhileUnsure());
            Assert.False(rest.LiftedWhileUnsure());
        }

        [Fact]
        public void PanRestFilter_FingersThatStop_GoBackToRest_ButACoastDoesNot()
        {
            var rest = new PanRestFilter();
            float dx = 50f;
            float dy = 0f;
            Assert.True(rest.Accept(ref dx, ref dy, false, false, out _));

            bool passedAfterStop = false;
            for (int i = 0; i < 20; i++)
            {
                dx = 0.1f;
                dy = 0f;
                bool passed = rest.Accept(ref dx, ref dy, false, false, out _);
                passedAfterStop |= passed && i >= 6;
            }

            Assert.False(passedAfterStop);

            var coast = new PanRestFilter();
            dx = 50f;
            coast.Accept(ref dx, ref dy, false, false, out _);
            for (int i = 0; i < 20; i++)
            {
                dx = 0.1f;
                dy = 0f;
                Assert.True(coast.Accept(ref dx, ref dy, true, false, out _));
            }
        }

        [Fact]
        public void FrameShareSmoother_ReleasesAShareEachFrame_AndOwesNothingAfterAFlush()
        {
            var smoother = new FrameShareSmoother { Share = 0.25f };
            Assert.True(smoother.Enabled);
            smoother.AddPan(80f, -40f);

            Assert.True(
                smoother.Release(smoother.Share, false, out float dx, out float dy, out float pinch)
            );
            Assert.Equal(20f, dx, 3);
            Assert.Equal(-10f, dy, 3);
            Assert.Equal(0f, pinch);

            Assert.False(smoother.Release(smoother.Share, true, out _, out _, out _));
            Assert.True(smoother.Release(1f, false, out dx, out dy, out _));
            Assert.Equal(60f, dx, 3);
            Assert.False(smoother.OwesPan);
            Assert.False(smoother.Release(1f, false, out _, out _, out _));
        }

        [Fact]
        public void FrameShareSmoother_OutsideZeroToOne_IsOff()
        {
            Assert.False(new FrameShareSmoother().Enabled);
            Assert.False(new FrameShareSmoother { Share = 1f }.Enabled);
        }

        [Fact]
        public void PinchTwistRule_TheClearerOneTakesTheGesture()
        {
            // Spread by 20% with the hand turned 0.1 rad: a pinch.
            float spread20 = PinchTwistRule.PinchTravel(1.2f);
            Assert.True(PinchTwistRule.PinchTakes(spread20, 0.1f));
            Assert.False(PinchTwistRule.TwistTakes(spread20, 0.1f));

            // Turned 0.5 rad with the spread up 5%: a twist.
            float spread5 = PinchTwistRule.PinchTravel(1.05f);
            Assert.True(PinchTwistRule.TwistTakes(spread5, 0.5f));
            Assert.False(PinchTwistRule.PinchTakes(spread5, 0.5f));

            // Neither is clear yet.
            float spread1 = PinchTwistRule.PinchTravel(1.01f);
            Assert.False(PinchTwistRule.PinchTakes(spread1, 0.05f));
            Assert.False(PinchTwistRule.TwistTakes(spread1, 0.05f));

            // Closing counts the same as spreading.
            Assert.Equal(PinchTwistRule.PinchTravel(2f), PinchTwistRule.PinchTravel(0.5f), 5);
        }
    }
}
