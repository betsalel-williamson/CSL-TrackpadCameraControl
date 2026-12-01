using System;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Conditioning (any platform). Which of pinch and twist a two-finger gesture is, when the
    /// recogniser reports scale and rotation together from the first movement: fingers turn a
    /// little in any pinch and spread a little in any twist. One takes the gesture once it is
    /// clear and outweighs the other. AppKit makes this call itself. Pure.
    /// </summary>
    public static class PinchTwistRule
    {
        /// <summary>A twist is clear once the rotation has added up to this much (radians).</summary>
        public const float RotationStartRadians = 0.14f;

        /// <summary>
        /// A pinch is clear once the fingers have moved apart or together by this fraction of
        /// their spread.
        /// </summary>
        public const float PinchStartTravel = 0.03f;

        /// <summary>
        /// How far the fingertips have moved apart or together for a zoom factor, as a fraction
        /// of their spread: the same measure as an angle in radians is of their travel around
        /// each other.
        /// </summary>
        public static float PinchTravel(float scale)
        {
            return scale > 0f ? (float)Math.Abs(Math.Log(scale)) : 0f;
        }

        /// <summary>
        /// <paramref name="spreadTravel"/>: how far the fingertips have moved apart or together,
        /// as a fraction of their spread (see <see cref="PinchTravel"/>).
        /// </summary>
        public static bool PinchTakes(float spreadTravel, float rotationRadians)
        {
            float travel = Math.Abs(spreadTravel);
            return travel >= PinchStartTravel && travel >= Math.Abs(rotationRadians);
        }

        public static bool TwistTakes(float spreadTravel, float rotationRadians)
        {
            float turned = Math.Abs(rotationRadians);
            return turned >= RotationStartRadians && turned > Math.Abs(spreadTravel);
        }
    }
}
