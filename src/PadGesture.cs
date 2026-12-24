using System;

namespace GameMusicOverlay
{
    /// Turns one controller's buttons and right stick into shortcuts. No Windows calls here, so it can be tested on its own.
    /// Hold the hold button, then: stick right/left = next/previous, up/down = volume,
    /// stick click = play or pause, stick click held = big panel.
    class PadGesture
    {
        public const ushort LeftBumper = 0x0100, RightBumper = 0x0200, StickClick = 0x0080;

        /// Everything in here has to be held. To use another button, change only this.
        public const ushort Hold = LeftBumper;

        // The hold must come first and last a moment, so a quick clutch press while looking around does nothing.
        const int HoldMs = 200, LongClickMs = 600, RepeatDelayMs = 400, RepeatMs = 120;
        const double Pushed = 0.75, Centered = 0.35;

        bool holding, ready, clicking, longDone;
        long heldSince, clickSince, nextRepeat;
        Act? repeating;

        /// Buttons are XInput's bits, x and y are the right stick from -1 to 1, now is in milliseconds.
        public Act? Feed(ushort buttons, double x, double y, long now)
        {
            if ((buttons & Hold) != Hold) { Reset(); return null; }
            if (!holding) { holding = true; heldSince = now; }

            var centered = Math.Abs(x) < Centered && Math.Abs(y) < Centered;
            var click = (buttons & StickClick) != 0;
            if (now - heldSince < HoldMs || !ready)
            {
                // A stick that was already pushed, or already clicked, has to be let go first.
                ready = now - heldSince >= HoldMs && centered && !click;
                return null;
            }

            if (clicking)
            {
                if (click)
                {
                    if (longDone || now - clickSince < LongClickMs) return null;
                    longDone = true;
                    return Act.Panel;
                }
                // Clicking tends to tilt the stick, so it has to center again before a flick counts.
                var tap = !longDone;
                clicking = ready = false;
                return tap ? Act.PlayPause : (Act?)null;
            }
            if (repeating != null)
            {
                if (centered) { repeating = null; return null; }
                var volume = repeating == Act.VolumeUp || repeating == Act.VolumeDown;
                if (!volume || Direction(x, y) != repeating || now < nextRepeat) return null;
                nextRepeat = now + RepeatMs;
                return repeating;
            }
            if (click) { clicking = true; longDone = false; clickSince = now; return null; }

            repeating = Direction(x, y);
            nextRepeat = now + RepeatDelayMs;
            return repeating;
        }

        public void Reset() { holding = ready = clicking = longDone = false; repeating = null; }

        /// Diagonals count as nothing, so changing the volume never skips a song.
        static Act? Direction(double x, double y)
        {
            double ax = Math.Abs(x), ay = Math.Abs(y);
            if (ax >= Pushed && ax > ay * 1.5) return x > 0 ? Act.Next : Act.Previous;
            if (ay >= Pushed && ay > ax * 1.5) return y > 0 ? Act.VolumeUp : Act.VolumeDown;
            return null;
        }
    }
}
