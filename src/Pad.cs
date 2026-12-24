using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace GameMusicOverlay
{
    enum PadUse { Off, Forza, AllGames }

    /// Reads Xbox-style controllers through XInput, the standard Windows way: no hook, nothing touches the game's process.
    /// The game still sees every button too.
    class Pad
    {
        const int Slots = 4, PollMs = 16, SearchMs = 3000, IdleMs = 500;

        [StructLayout(LayoutKind.Sequential)]
        struct State { public uint Packet; public ushort Buttons; public byte LeftTrigger, RightTrigger; public short LeftX, LeftY, RightX, RightY; }

        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint slot, out State state);

        readonly Settings cfg;
        readonly PadGesture[] gestures = new PadGesture[Slots];
        readonly PadSongs[] songs = new PadSongs[Slots];
        readonly bool[] connected = new bool[Slots], held = new bool[Slots], allowed = new bool[Slots];

        /// Raised on the controller thread.
        public event Action<Act> Pressed;

        public Pad(Settings cfg)
        {
            this.cfg = cfg;
            for (var i = 0; i < Slots; i++) { gestures[i] = new PadGesture(); songs[i] = new PadSongs(); }
        }

        public void Start() => new Thread(Loop) { IsBackground = true, Name = "Controller" }.Start();

        public static int Count()
        {
            var n = 0;
            for (uint i = 0; i < Slots; i++) if (XInputGetState(i, out _) == 0) n++;
            return n;
        }

        void Loop()
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                long nextSearch = 0;
                while (true)
                {
                    if (cfg.Pad == PadUse.Off)
                    {
                        for (var i = 0; i < Slots; i++) { gestures[i].Reset(); songs[i].Reset(); }
                        Thread.Sleep(IdleMs);
                        continue;
                    }
                    var now = clock.ElapsedMilliseconds;
                    // Asking about an empty slot is slow, so those are only tried every few seconds.
                    var search = now >= nextSearch;
                    if (search) nextSearch = now + SearchMs;
                    var any = false;
                    for (var i = 0; i < Slots; i++)
                    {
                        if (!connected[i] && !search) continue;
                        connected[i] = XInputGetState((uint)i, out var s) == 0;
                        if (connected[i]) { any = true; Read(i, s, now); }
                        else { gestures[i].Reset(); songs[i].Reset(); held[i] = false; }
                    }
                    Thread.Sleep(any ? PollMs : IdleMs);
                }
            }
            catch (Exception e) { Log.Write("Controller", e); }
        }

        static bool ForzaInFront() => Theme.FrontApp().StartsWith("ForzaHorizon", StringComparison.OrdinalIgnoreCase);

        void Read(int i, State s, long now)
        {
            var song = songs[i].Feed(s.Buttons, s.RightTrigger, now);
            if (song != null && ForzaInFront()) Pressed?.Invoke(song.Value);

            // The game in front is looked up once per hold, not on every read.
            var hold = (s.Buttons & PadGesture.Hold) == PadGesture.Hold;
            if (hold && !held[i])
            {
                var forza = ForzaInFront();
                allowed[i] = forza || cfg.Pad == PadUse.AllGames;
                gestures[i].SongsOnStick = !forza;
            }
            held[i] = hold;
            if (!hold || !allowed[i]) { gestures[i].Reset(); return; }
            var act = gestures[i].Feed(s.Buttons, s.RightX / 32767.0, s.RightY / 32767.0, now);
            if (act != null) Pressed?.Invoke(act.Value);
        }
    }
}
