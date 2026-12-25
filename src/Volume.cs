using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace GameMusicOverlay
{
    /// Changes one app's level in the Windows volume mixer, so game sound stays as it is.
    static class AppVolume
    {
        /// Returns the new level (0 to 1), or null when the app has no sound session.
        public static float? Change(string process, Func<float, float> change)
        {
            var found = new List<ISimpleAudioVolume>();
            float? result = null;
            try
            {
                var pids = new HashSet<uint>(Process.GetProcessesByName(process).Select(p => (uint)p.Id));
                if (pids.Count == 0) return null;
                var devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
                Marshal.ThrowExceptionForHR(devices.EnumAudioEndpoints(0, 1, out var all));
                all.GetCount(out var n);
                for (uint i = 0; i < n; i++)
                {
                    all.Item(i, out var dev);
                    var iid = typeof(IAudioSessionManager2).GUID;
                    if (dev.Activate(ref iid, 23, IntPtr.Zero, out var o) != 0) continue;
                    if (((IAudioSessionManager2)o).GetSessionEnumerator(out var sessions) != 0) continue;
                    sessions.GetCount(out var m);
                    for (int j = 0; j < m; j++)
                    {
                        if (sessions.GetSession(j, out var s) != 0) continue;
                        if (s is IAudioSessionControl2 c && c.GetProcessId(out var pid) >= 0 && pids.Contains(pid)
                            && s is ISimpleAudioVolume v) found.Add(v);
                    }
                }
                if (found.Count == 0) return null;
                found[0].GetMasterVolume(out var level);
                var next = Math.Max(0f, Math.Min(1f, change(level)));
                result = next;
                if (Math.Abs(next - level) < 0.0005f) return next;
                var none = Guid.Empty;
                foreach (var v in found) v.SetMasterVolume(next, ref none);
            }
            catch (Exception e) { Log.Write("Volume", e); }
            return result;
        }

        public static float? Get(string process) => Change(process, v => v);

        static float beforeMute = 0.5f;
        /// Silences the app, or brings back the level it had before.
        public static float? Mute(string process) => Change(process, v => { if (v <= 0) return beforeMute; beforeMute = v; return 0; });

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection c); }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint n);
            [PreserveSig] int Item(uint i, out IMMDevice d);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o);
        }

        [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionManager2
        {
            [PreserveSig] int GetAudioSessionControl(IntPtr g, uint f, IntPtr o);
            [PreserveSig] int GetSimpleAudioVolume(IntPtr g, uint f, IntPtr o);
            [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator e);
        }

        [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionEnumerator
        {
            [PreserveSig] int GetCount(out int n);
            [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s);
        }

        [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioSessionControl2
        {
            // IAudioSessionControl
            [PreserveSig] int GetState(IntPtr p);
            [PreserveSig] int GetDisplayName(IntPtr p);
            [PreserveSig] int SetDisplayName(IntPtr p, IntPtr g);
            [PreserveSig] int GetIconPath(IntPtr p);
            [PreserveSig] int SetIconPath(IntPtr p, IntPtr g);
            [PreserveSig] int GetGroupingParam(IntPtr p);
            [PreserveSig] int SetGroupingParam(IntPtr p, IntPtr g);
            [PreserveSig] int RegisterAudioSessionNotification(IntPtr p);
            [PreserveSig] int UnregisterAudioSessionNotification(IntPtr p);
            // IAudioSessionControl2
            [PreserveSig] int GetSessionIdentifier(IntPtr p);
            [PreserveSig] int GetSessionInstanceIdentifier(IntPtr p);
            [PreserveSig] int GetProcessId(out uint pid);
        }

        [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISimpleAudioVolume
        {
            [PreserveSig] int SetMasterVolume(float v, ref Guid ctx);
            [PreserveSig] int GetMasterVolume(out float v);
        }
    }
}
