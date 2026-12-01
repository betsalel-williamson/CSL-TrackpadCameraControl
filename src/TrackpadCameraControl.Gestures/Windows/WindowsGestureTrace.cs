using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace TrackpadCameraControl.Gestures
{
    /// <summary>
    /// Diagnostics (Windows, dev builds). Totals for the gesture in progress and the last
    /// updates Windows reported against what was passed on, written out when it ends.
    /// </summary>
    internal sealed class WindowsGestureTrace
    {
        private const int Keep = 140;

        private readonly Queue<string> _updates = new Queue<string>();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Queue<string> _contest = new Queue<string>();
        private readonly Stopwatch _contestClock = new Stopwatch();
        private string _lastOwner;
        private float _lastX;
        private float _lastY;
        private float _panX;
        private float _panY;
        private float _pinch;
        private float _rotate;
        private float _coastPan;
        private int _frames;
        private int _coastFrames;
        private bool _coasting;

        public bool Enabled { get; set; }

        public void Coasting()
        {
            if (!Enabled)
            {
                return;
            }

            _coasting = true;
        }

        /// <summary>A frame was passed on to the camera.</summary>
        public void Passed(GestureFrame frame)
        {
            if (!Enabled)
            {
                return;
            }

            _frames++;
            _panX += frame.centroidDeltaX;
            _panY += frame.centroidDeltaY;
            _pinch += frame.pinchScaleDelta;
            _rotate += frame.rotateDelta;
            if (_coasting)
            {
                _coastFrames++;
                _coastPan += Math.Abs(frame.centroidDeltaX) + Math.Abs(frame.centroidDeltaY);
            }
        }

        /// <summary>Windows reported a pan offset; <paramref name="passed"/> is what went straight on.</summary>
        public void Reported(float x, float y, bool tracking, bool wasPassed, GestureFrame passed)
        {
            if (Enabled && tracking)
            {
                // ms since the last update : what Windows reported > what was passed on
                string entry =
                    _clock.ElapsedMilliseconds
                    + ":"
                    + (x - _lastX).ToString("F2")
                    + ","
                    + (y - _lastY).ToString("F2")
                    + (
                        wasPassed
                            ? ">"
                                + passed.centroidDeltaX.ToString("F1")
                                + ","
                                + passed.centroidDeltaY.ToString("F1")
                            : ""
                    );
                if (_updates.Count >= Keep)
                {
                    _updates.Dequeue();
                }

                _updates.Enqueue(entry);
                _clock.Reset();
                _clock.Start();
            }

            _lastX = x;
            _lastY = y;
        }

        /// <summary>
        /// Pinch against twist, for one update: Direct Manipulation's zoom factor so far, the
        /// recogniser's spread so far (log), how far the fingers have turned so far (radians),
        /// and which of them has the gesture.
        /// </summary>
        public void Contest(float scale, float contactSpread, float rotationTotal, string owner)
        {
            if (!Enabled || _contest.Count >= Keep)
            {
                return;
            }

            float spread = scale > 0f ? (float)Math.Log(scale) : 0f;
            string entry =
                _contestClock.ElapsedMilliseconds
                + ":"
                + spread.ToString("F3")
                + "|"
                + contactSpread.ToString("F3")
                + "/"
                + rotationTotal.ToString("F3")
                + (owner == _lastOwner ? "" : "=" + owner);
            _lastOwner = owner;
            _contest.Enqueue(entry);
            _contestClock.Reset();
            _contestClock.Start();
        }

        /// <summary>The gesture ended: write it out and start afresh.</summary>
        public void Finish(Action<string> log)
        {
            if (Enabled && _frames > 0)
            {
                log(
                    "gesture: frames="
                        + _frames
                        + " inertia="
                        + _coastFrames
                        + "("
                        + _coastPan.ToString("F0")
                        + "px)"
                        + " pan="
                        + _panX.ToString("F0")
                        + ","
                        + _panY.ToString("F0")
                        + " pinch="
                        + _pinch.ToString("F3")
                        + " rotate="
                        + _rotate.ToString("F0")
                );
            }

            if (Enabled && _updates.Count > 0)
            {
                log("trace (ms:reported>passed): " + string.Join(" ", _updates.ToArray()));
            }

            if (Enabled && _contest.Count > 0)
            {
                // ms since the last entry : spread travel / turn travel, "=Owner" when it changes
                log(
                    "contest (ms:zoom spread|contact spread/turn): "
                        + string.Join(" ", _contest.ToArray())
                );
            }

            _contest.Clear();
            _lastOwner = null;
            _updates.Clear();
            _panX = 0f;
            _panY = 0f;
            _pinch = 0f;
            _rotate = 0f;
            _coastPan = 0f;
            _frames = 0;
            _coastFrames = 0;
            _coasting = false;
        }
    }
}
