using System;

namespace GameMusicOverlay
{
    /// Turns one controller's buttons and right stick into shortcuts. No Windows calls here, so it can be tested on its own.
    /// Hold the hold button, then: stick right/left = next/previous (unless the D-pad does that), up/down = volume,
    /// stick click = play or pause, stick click held = big panel.
    class PadGesture
    {
        public const ushort LeftBumper = 0x0100, RightBumper = 0x0200, StickClick = 0x0080;

        /// Everything in here has to be held. To use another button, change only this.
        public const ushort Hold = LeftBumper;

        // The hold must come first and last a moment, so a quick clutch press while looking around does nothing.
        const int HoldMs = 200, LongClickMs = 600, RepeatDelayMs = 400, RepeatMs = 120;
        const double Pushed = 0.75, Centered = 0.35;

        /// False where the D-pad changes songs instead.
        public bool SongsOnStick = true;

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
        Act? Direction(double x, double y)
        {
            double ax = Math.Abs(x), ay = Math.Abs(y);
            if (SongsOnStick && ax >= Pushed && ax > ay * 1.5) return x > 0 ? Act.Next : Act.Previous;
            if (ay >= Pushed && ay > ax * 1.5) return y > 0 ? Act.VolumeUp : Act.VolumeDown;
            return null;
        }
    }

    /// D-pad right/left = next/previous song, with nothing held. For Forza Horizon, where those buttons can be freed.
    /// The D-pad also moves through menus, and the app can't see whether one is open. So it counts only after
    /// the accelerator was used, and stops counting when a button that opens a menu or the map is pressed.
    class PadSongs
    {
        const ushort Up = 1, Down = 2, Left = 4, Right = 8, Menu = 0x10, View = 0x20, Dpad = Up | Down | Left | Right;
        const byte Pulled = 60;
        const int AnnaMs = 3000;   // D-pad down opens ANNA, whose choices are also on the D-pad

        bool driving;
        ushort last = Dpad;        // whatever is down at the start has to be let go first
        long quietUntil;

        public Act? Feed(ushort buttons, byte accelerator, long now)
        {
            if ((buttons & (Menu | View | Up)) != 0) driving = false;
            else if (accelerator >= Pulled) driving = true;
            if ((buttons & Down) != 0) quietUntil = now + AnnaMs;

            var pad = (ushort)(buttons & Dpad);
            var pressed = last == 0 && pad != 0;
            last = pad;
            if (!pressed || !driving || now < quietUntil) return null;
            return pad == Right ? Act.Next : pad == Left ? Act.Previous : (Act?)null;
        }

        public void Reset() { driving = false; last = Dpad; quietUntil = 0; }
    }
}
