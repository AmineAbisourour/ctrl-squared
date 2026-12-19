// What Claude is doing with sound: whether it is recording (a call is on) and whether it is speaking.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

static class Mic
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDeviceEnumerator { [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IDevices devices); }
    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevices { [PreserveSig] int GetCount(out int n); [PreserveSig] int Item(int i, out IDevice d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDevice { [PreserveSig] int Activate(ref Guid id, int context, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessionManager { int Unused1(); int Unused2(); [PreserveSig] int GetSessionEnumerator(out ISessions s); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions { [PreserveSig] int GetCount(out int n); [PreserveSig] int GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession
    {
        int GetState(out int s); int U1(); int U2(); int U3(); int U4(); int U5(); int U6(); int U7(); int U8(); int U9(); int U10();
        [PreserveSig] int GetProcessId(out uint pid);
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IVolume
    {
        int SetMasterVolume(float v, ref Guid context); int GetMasterVolume(out float v);
        [PreserveSig] int SetMute(int mute, ref Guid context); [PreserveSig] int GetMute(out int mute);
    }

    [ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMeter { [PreserveSig] int GetPeakValue(out float peak); }

    // Is sound coming out of Claude right now? Call from one thread; the list of streams is refreshed every few seconds.
    static System.Collections.Generic.List<IMeter> meters;
    static DateTime metersAt;
    public static bool Speaking()
    {
        try
        {
            if (meters == null || (DateTime.UtcNow - metersAt).TotalSeconds > 3)
            {
                meters = new System.Collections.Generic.List<IMeter>();
                metersAt = DateTime.UtcNow;
                foreach (object s in ClaudeStreams(0)) meters.Add((IMeter)s);
            }
            foreach (var m in meters) { float peak; if (m.GetPeakValue(out peak) == 0 && peak > 0.002f) return true; }
        }
        catch (Exception e) { Trace.WriteLine(e); meters = null; }
        return false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct ProcessEntry
    {
        public int Size, Usage, Id; public IntPtr Heap; public int Module, Threads, Parent, Priority, Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
    }
    [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(int what, int id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr snap, ref ProcessEntry e);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr snap, ref ProcessEntry e);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);

    // Calls record through Claude's audio service, a process started by the main Claude process. Claude's
    // dictation records in the main process itself, so the two can be told apart by who started them.
    static readonly System.Collections.Generic.Dictionary<uint, bool> isCall = new System.Collections.Generic.Dictionary<uint, bool>();
    static bool IsCallProcess(uint pid)
    {
        lock (isCall)
        {
            bool known;
            if (isCall.TryGetValue(pid, out known)) return known;
            var names = new System.Collections.Generic.Dictionary<int, string>();
            int parent = 0;
            IntPtr snap = CreateToolhelp32Snapshot(2, 0);
            var e = new ProcessEntry { Size = Marshal.SizeOf(typeof(ProcessEntry)) };
            for (bool more = Process32FirstW(snap, ref e); more; more = Process32NextW(snap, ref e))
            {
                names[e.Id] = e.File;
                if (e.Id == (int)pid) parent = e.Parent;
            }
            CloseHandle(snap);
            string by;
            return isCall[pid] = names.TryGetValue(parent, out by) && by.Equals("claude.exe", StringComparison.OrdinalIgnoreCase);
        }
    }

    // Claude's sound streams: 0 for what it plays, 1 for what it records.
    static System.Collections.Generic.List<object> ClaudeStreams(int flow)
    {
        var found = new System.Collections.Generic.List<object>();
        IDevices devices;
        int n;
        if (((IDeviceEnumerator)new DeviceEnumerator()).EnumAudioEndpoints(flow, 1, out devices) != 0) return found; // devices in use
        devices.GetCount(out n);
        for (int d = 0; d < n; d++)
        {
            IDevice device; object o; ISessions sessions; int count;
            Guid id = typeof(ISessionManager).GUID;
            if (devices.Item(d, out device) != 0 || device.Activate(ref id, 23, IntPtr.Zero, out o) != 0) continue;
            if (((ISessionManager)o).GetSessionEnumerator(out sessions) != 0) continue;
            sessions.GetCount(out count);
            for (int i = 0; i < count; i++)
            {
                object s; uint pid;
                if (sessions.GetSession(i, out s) != 0) continue;
                ((ISession)s).GetProcessId(out pid);
                try
                {
                    using (var p = Process.GetProcessById((int)pid))
                        if (p.ProcessName.Equals("claude", StringComparison.OrdinalIgnoreCase)) found.Add(s);
                }
                catch (ArgumentException) { }
            }
        }
        return found;
    }

    // Looks at the microphone streams of calls. Closes or opens Claude's microphone if asked: Windows ties all
    // of Claude's streams to one mute, so that includes dictation. Returns how many call streams were found,
    // and reports whether all are closed.
    static int Each(bool? set, out bool allMuted) { int active; return Each(set, out allMuted, out active); }
    static int Each(bool? set, out bool allMuted, out int active)
    {
        int found = 0;
        active = 0;
        allMuted = true;
        foreach (object s in ClaudeStreams(1))
        {
            int muted, state;
            Guid none = Guid.Empty;
            uint pid;
            ((ISession)s).GetProcessId(out pid);
            bool call = IsCallProcess(pid);
            var volume = (IVolume)s;
            if (set != null) volume.SetMute(set.Value ? 1 : 0, ref none);
            if (!call) continue;
            volume.GetMute(out muted);
            found++;
            ((ISession)s).GetState(out state);
            if (state == 1) active++;
            if (muted == 0) allMuted = false;
        }
        return found;
    }

    // Claude is recording something other than a call right now, such as dictation.
    public static bool Dictating()
    {
        try
        {
            foreach (object s in ClaudeStreams(1))
            {
                uint pid; int state;
                ((ISession)s).GetProcessId(out pid);
                ((ISession)s).GetState(out state);
                if (state == 1 && !IsCallProcess(pid)) return true;
            }
        }
        catch (Exception e) { Trace.WriteLine(e); }
        return false;
    }

    // Closes or opens the microphone for Claude only, in the Windows sound mixer: instant and silent. Windows remembers it, so it must be opened again when a call ends.
    public static void SetClosed(bool closed)
    {
        bool all;
        try { Each(closed, out all); } catch (Exception e) { Trace.WriteLine(e); }
    }
    // Claude is recording a call right now. During a call this holds even while muted. Null if Windows can't say.
    public static bool? InUse()
    {
        bool all; int active;
        try { Each(null, out all, out active); return active > 0; } catch (Exception e) { Trace.WriteLine(e); return null; }
    }
    public static string Describe()
    {
        bool all;
        int n = Each(null, out all);
        return n == 0 ? "no Claude microphone stream" : n + " stream(s), Windows mute " + (all ? "ON" : "off");
    }
}
