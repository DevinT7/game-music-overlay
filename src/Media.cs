using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media;
using Windows.Media.Control;
using Manager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace GameMusicOverlay
{
    /// Reads and controls the music app through Windows' own media controls (no Spotify login needed).
    class Media
    {
        public string Title = "", Artist = "", AppId = "";
        public BitmapSource Art;
        public ArtColors Colors = ArtColors.None;
        public bool Playing, CanSeek, Shuffle, Repeat, CanShuffle, CanRepeat;
        public TimeSpan Length;
        TimeSpan position;
        DateTimeOffset positionAt;

        public bool HasTrack => Title != "";
        /// Raised on the UI thread. The flag is true when a different song started.
        public event Action<bool> Changed;

        readonly Dispatcher ui = Dispatcher.CurrentDispatcher;
        readonly DispatcherTimer debounce;
        Manager manager;
        Session session;
        string lastKey;
        bool refreshing, again;

        public Media()
        {
            debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            debounce.Tick += async (s, e) => { debounce.Stop(); await Refresh(); };
        }

        public async Task Start()
        {
            manager = await Manager.RequestAsync();
            manager.SessionsChanged += (s, e) => Queue();
            manager.CurrentSessionChanged += (s, e) => Queue();
            await Refresh();
        }

        // Windows raises these on background threads and often several times per song.
        void Queue() => ui.BeginInvoke(new Action(() => { debounce.Stop(); debounce.Start(); }));
        void OnProps(Session s, MediaPropertiesChangedEventArgs e) => Queue();
        void OnPlayback(Session s, PlaybackInfoChangedEventArgs e) => Queue();
        void OnTimeline(Session s, TimelinePropertiesChangedEventArgs e) => ui.BeginInvoke(new Action(ReadTimeline));

        static bool IsPlaying(Session s)
        {
            try { return s.GetPlaybackInfo()?.PlaybackStatus == Status.Playing; } catch { return false; }
        }

        /// Spotify first, unless it is silent while something else is playing.
        Session Pick()
        {
            var all = manager.GetSessions().ToList();
            var spotify = all.FirstOrDefault(s => s.SourceAppUserModelId.IndexOf("spotify", StringComparison.OrdinalIgnoreCase) >= 0);
            if (spotify != null && IsPlaying(spotify)) return spotify;
            return all.FirstOrDefault(IsPlaying) ?? spotify ?? manager.GetCurrentSession();
        }

        public async Task Refresh()
        {
            if (manager == null) return;
            if (refreshing) { again = true; return; }
            refreshing = true;
            try
            {
                do { again = false; await Read(); } while (again);
            }
            catch (Exception e) { Log.Write("Refresh", e); }
            finally { refreshing = false; }
        }

        async Task Read()
        {
            var next = Pick();
            if (next?.SourceAppUserModelId != session?.SourceAppUserModelId || next == null || session == null)
            {
                if (session != null)
                {
                    session.MediaPropertiesChanged -= OnProps;
                    session.PlaybackInfoChanged -= OnPlayback;
                    session.TimelinePropertiesChanged -= OnTimeline;
                }
                session = next;
                if (session != null)
                {
                    session.MediaPropertiesChanged += OnProps;
                    session.PlaybackInfoChanged += OnPlayback;
                    session.TimelinePropertiesChanged += OnTimeline;
                }
            }
            if (session == null)
            {
                Title = Artist = AppId = ""; Art = null; Colors = ArtColors.None; Playing = CanSeek = Shuffle = Repeat = CanShuffle = CanRepeat = false; Length = TimeSpan.Zero;
                Changed?.Invoke(false);
                return;
            }

            AppId = session.SourceAppUserModelId;
            var info = session.GetPlaybackInfo();
            Playing = info?.PlaybackStatus == Status.Playing;
            CanSeek = info?.Controls?.IsPlaybackPositionEnabled == true;
            CanShuffle = info?.Controls?.IsShuffleEnabled == true;
            CanRepeat = info?.Controls?.IsRepeatEnabled == true;
            Shuffle = info?.IsShuffleActive == true;
            Repeat = (info?.AutoRepeatMode ?? MediaPlaybackAutoRepeatMode.None) != MediaPlaybackAutoRepeatMode.None;
            ReadTimeline();
            var p = await session.TryGetMediaPropertiesAsync();
            if (p == null) return;
            Title = p.Title ?? "";
            Artist = p.Artist ?? "";
            Art = await ReadArt(p.Thumbnail);
            Colors = ArtColors.From(Art);
            var key = Title + "\n" + Artist;
            var isNew = lastKey != null && key != lastKey && Title != "";
            if (Title != "") lastKey = key;
            Changed?.Invoke(isNew);
        }

        void ReadTimeline()
        {
            try
            {
                var t = session?.GetTimelineProperties();
                if (t == null) return;
                Length = t.EndTime - t.StartTime;
                position = t.Position - t.StartTime;
                positionAt = t.LastUpdatedTime;
            }
            catch (Exception e) { Log.Write("Timeline", e); }
        }

        public TimeSpan Position
        {
            get
            {
                var p = position;
                if (Playing && positionAt.Year > 2000) p += DateTimeOffset.Now - positionAt;
                return p < TimeSpan.Zero ? TimeSpan.Zero : p > Length ? Length : p;
            }
        }

        static async Task<BitmapSource> ReadArt(Windows.Storage.Streams.IRandomAccessStreamReference r)
        {
            if (r == null) return null;
            try
            {
                using (var stream = await r.OpenReadAsync())
                using (var mem = new MemoryStream())
                {
                    await stream.AsStreamForRead().CopyToAsync(mem);
                    mem.Position = 0;
                    var b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;
                    b.DecodePixelWidth = 240;
                    b.StreamSource = mem;
                    b.EndInit();
                    b.Freeze();
                    return b;
                }
            }
            catch (Exception e) { Log.Write("Album art", e); return null; }
        }

        public async Task Toggle() { if (session != null) await session.TryTogglePlayPauseAsync(); }
        public async Task Next() { if (session != null) await session.TrySkipNextAsync(); }
        public async Task Previous() { if (session != null) await session.TrySkipPreviousAsync(); }
        public async Task ToggleShuffle() { if (session != null && CanShuffle) await session.TryChangeShuffleActiveAsync(!Shuffle); }
        /// Repeats the playlist or album, or stops repeating.
        public async Task ToggleRepeat()
        {
            if (session != null && CanRepeat)
                await session.TryChangeAutoRepeatModeAsync(Repeat ? MediaPlaybackAutoRepeatMode.None : MediaPlaybackAutoRepeatMode.List);
        }
        public async Task Seek(TimeSpan t)
        {
            if (session == null || !CanSeek) return;
            position = t; positionAt = DateTimeOffset.Now;
            await session.TryChangePlaybackPositionAsync(t.Ticks);
        }

        /// Process whose volume belongs to the current music app.
        public string ProcessName
        {
            get
            {
                var id = AppId.ToLowerInvariant();
                if (id == "" || id.Contains("spotify")) return "Spotify";
                if (id.Contains("msedge") || id.Contains("microsoftedge")) return "msedge";
                if (id.Contains("chrome")) return "chrome";
                if (id.Contains("firefox") || id == "308046b0af4a39cb") return "firefox";
                if (id.Contains("applemusic")) return "AppleMusic";
                return Path.GetFileNameWithoutExtension(id);
            }
        }

        internal void Fake(string title, string artist, BitmapSource art, bool playing)
        {
            Title = title; Artist = artist; Art = art; Colors = ArtColors.From(art); Playing = playing; CanSeek = CanShuffle = CanRepeat = Shuffle = true;
            Length = TimeSpan.FromSeconds(222); position = TimeSpan.FromSeconds(84); positionAt = default;
        }
    }
}
