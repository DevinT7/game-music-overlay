using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace GameMusicOverlay
{
    /// Looks for a newer version on the project's GitHub releases page and, when asked, swaps the app's files for it.
    class Updater
    {
        [DataContract] class Release
        {
            [DataMember(Name = "tag_name")] public string Tag = "";
            [DataMember(Name = "assets")] public Asset[] Assets = null;
        }
        [DataContract] class Asset
        {
            [DataMember(Name = "name")] public string Name = "";
            [DataMember(Name = "browser_download_url")] public string Url = "";
            [DataMember(Name = "digest")] public string Digest = "";
        }

        const string ZipName = "GameMusicOverlay.zip", ExeName = "GameMusicOverlay.exe", StartedName = "GameMusicOverlay.Updated";
        static readonly Assembly Me = typeof(Updater).Assembly;
        static readonly string Folder = Path.GetDirectoryName(Me.Location),
            Staging = Path.Combine(Settings.Folder, "update"),
            Previous = Path.Combine(Folder, "GameMusicOverlay.previous");   // next to the app: a running .exe can be moved, but only within its drive
        static readonly HttpClient http = MakeClient();

        public static readonly Version Current = Short(Me.GetName().Version);
        public static readonly string Page = Address("ReleasePage");

        readonly List<string> added = new List<string>(), moved = new List<string>();
        Asset zip;

        /// The newer version on offer, or null.
        public Version Available { get; private set; }
        public bool Busy { get; private set; }
        /// What the button in Settings says.
        public string Label { get; private set; } = "Check now";
        public event Action Changed;

        static string Address(string name) => Me.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == name).Value;
        static Version Short(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        static HttpClient MakeClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("GameMusicOverlay/" + Short(Me.GetName().Version));
            return c;
        }

        void Set(string label, bool busy) { Label = label; Busy = busy; Changed?.Invoke(); }

        /// False when GitHub could not be reached or gave an unusable answer.
        public async Task<bool> Check()
        {
            if (Busy) return true;
            Set("Checking...", true);
            try
            {
                Release r;
                using (var answer = await http.GetAsync(Address("ReleaseFeed")))
                {
                    answer.EnsureSuccessStatusCode();
                    using (var s = await answer.Content.ReadAsStreamAsync())
                        r = (Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(s);
                }
                var latest = Short(Version.Parse(r.Tag.TrimStart('v')));
                var file = r.Assets?.FirstOrDefault(a => a.Name == ZipName);
                var newer = latest > Current;
                if (newer && file == null) throw new InvalidDataException("Release " + r.Tag + " has no " + ZipName);
                zip = newer ? file : null;
                Available = newer ? latest : null;
                Set(newer ? "Update to " + latest : "Up to date", false);
                return true;
            }
            catch (Exception e)
            {
                Log.Write("Update check", e);
                Set(Available != null ? "Update to " + Available : "Couldn't check", false);
                return false;
            }
        }

        /// Downloads and checks the new version, then puts it in place of this one. On failure everything stays as it was.
        public async Task<bool> Install()
        {
            if (Busy || Available == null) return false;
            Set("Updating...", true);
            try
            {
                if (!zip.Url.StartsWith(Address("ReleaseDownloads"), StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unexpected address " + zip.Url);
                var data = await http.GetByteArrayAsync(zip.Url);
                await Task.Run(() => { Unpack(data); Swap(); });
                return true;
            }
            catch (Exception e)
            {
                Log.Write("Update", e);
                Undo();
                return false;
            }
        }

        void Unpack(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var hash = "sha256:" + BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
                if (hash != zip.Digest) throw new InvalidDataException("The download is damaged");
            }
            if (Directory.Exists(Staging)) Directory.Delete(Staging, true);
            using (var archive = new ZipArchive(new MemoryStream(data)))
                foreach (var e in archive.Entries.Where(x => x.Name != ""))
                {
                    // Everything in the zip sits in one top folder, which is dropped here.
                    var name = e.FullName.Replace('\\', '/');
                    var to = Path.GetFullPath(Path.Combine(Staging, name.Substring(name.IndexOf('/') + 1)));
                    if (!to.StartsWith(Staging + Path.DirectorySeparatorChar)) throw new InvalidDataException("Bad path in the zip: " + name);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    e.ExtractToFile(to);
                }
            var exe = AssemblyName.GetAssemblyName(Path.Combine(Staging, ExeName));
            if (exe.Name != Me.GetName().Name || Short(exe.Version) != Available) throw new InvalidDataException("The download is not version " + Available);
        }

        void Swap()
        {
            added.Clear(); moved.Clear();
            if (Directory.Exists(Previous)) Directory.Delete(Previous, true);
            // The program itself goes last.
            foreach (var from in Directory.GetFiles(Staging, "*", SearchOption.AllDirectories).OrderBy(f => Path.GetFileName(f) == ExeName))
            {
                var name = from.Substring(Staging.Length + 1);
                if (name == ExeName) name = Path.GetFileName(Me.Location);
                string to = Path.Combine(Folder, name), old = Path.Combine(Previous, name);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                if (File.Exists(to))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(old));
                    File.Move(to, old);
                    moved.Add(name);
                }
                added.Add(name);
                File.Copy(from, to);
            }
        }

        /// Puts the old files back.
        public void Undo()
        {
            foreach (var name in added) Attempt(() => File.Delete(Path.Combine(Folder, name)));
            foreach (var name in moved) Attempt(() => File.Move(Path.Combine(Previous, name), Path.Combine(Folder, name)));
            // Files that could not be put back stay in that folder.
            if (moved.All(name => !File.Exists(Path.Combine(Previous, name)))) CleanUp();
            added.Clear(); moved.Clear();
            Set("Update to " + Available, false);
        }

        /// Starts the new version and waits until it says it is running.
        public async Task<bool> StartNew()
        {
            using (var started = new EventWaitHandle(false, EventResetMode.ManualReset, StartedName))
            {
                Process p = null;
                try
                {
                    p = Process.Start(new ProcessStartInfo(Me.Location, "--quiet --updated") { UseShellExecute = false });
                    for (int i = 0; i < 60 && !p.HasExited; i++)
                    {
                        if (started.WaitOne(0)) return true;
                        await Task.Delay(500);
                    }
                    Log.Write("The new version did not start");
                    if (!p.HasExited) { p.Kill(); p.WaitForExit(5000); }
                }
                catch (Exception e) { Log.Write("Starting the new version", e); }
                return false;
            }
        }

        /// Called by the new version once it is up, so the old one can close.
        public static void SayStarted()
        {
            if (EventWaitHandle.TryOpenExisting(StartedName, out var e)) using (e) e.Set();
        }

        /// Removes what an update left behind.
        public static void CleanUp()
        {
            foreach (var d in new[] { Staging, Previous })
                Attempt(() => { if (Directory.Exists(d)) Directory.Delete(d, true); });
        }

        static void Attempt(Action a) { try { a(); } catch (Exception e) { Log.Write("Update files", e); } }
    }
}
