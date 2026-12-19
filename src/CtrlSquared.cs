// A global shortcut (double-tap Left Ctrl by default): start a Claude voice call without leaving the current screen.
// Presses the Claude app's own buttons through Windows UI Automation and shows a small pop-up
// that never takes focus. Keys are only compared in memory; none are stored or sent.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

static class Native
{
    public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential)]
    public struct KeyInfo { public int vk, scan, flags, time; public IntPtr extra; }
    [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc p, IntPtr mod, uint thread);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] public static extern bool LockSetForegroundWindow(uint code);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int how);
    [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint which);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, uint flags);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint from, uint to, bool on);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
}

// Recognises two quick, clean taps of the chosen key. Shortcuts such as Ctrl+C or Ctrl+click never count.
class DoubleTap
{
    const int MaxHold = 300;
    readonly Native.HookProc proc;
    IntPtr hook;
    readonly Action<bool> fired; // true when the list key (Shift) was held
    bool list;
    bool down, clean;
    int downAt, lastTap;
    bool haveTap;

    public DoubleTap(Action<bool> onFire)
    {
        fired = onFire;
        proc = Hook;
    }
    public void Start()
    {
        if (hook != IntPtr.Zero) return;
        down = haveTap = false;
        list = IsListKeyDown();
        hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0);
        if (hook == IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
    }
    public void Stop() { if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }

    // Shift asks for the session list. When the shortcut is itself a Shift key, Ctrl does that job.
    static bool IsListKey(int vk) { return Config.TapKey == 0xA0 || Config.TapKey == 0xA1 ? vk == 0xA2 || vk == 0xA3 : vk == 0xA0 || vk == 0xA1; }
    static bool IsListKeyDown() { foreach (int k in new[] { 0xA0, 0xA1, 0xA2, 0xA3 }) if (IsListKey(k) && Native.GetAsyncKeyState(k) < 0) return true; return false; }

    static bool MouseUsed()
    {
        bool used = false;
        foreach (int b in new[] { 1, 2, 4 }) if (Native.GetAsyncKeyState(b) != 0) used = true;
        return used;
    }

    IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            var k = (Native.KeyInfo)Marshal.PtrToStructure(l, typeof(Native.KeyInfo));
            bool isDown = (int)w == 0x100 || (int)w == 0x104;
            if (k.scan == 0x21D) { } // the extra Ctrl that Windows adds to AltGr
            else if (IsListKey(k.vk))
            {
                // It has to be held through both taps; its own key repeats are ignored.
                if (isDown != list) { list = isDown; clean = false; haveTap = false; }
            }
            else if (k.vk != Config.TapKey) { clean = false; haveTap = false; }
            else if (isDown)
            {
                if (!down)
                {
                    bool mouse = MouseUsed();   // also clears clicks made before this tap
                    down = true; clean = true; downAt = k.time;
                    if (haveTap && (mouse || k.time - lastTap > Config.TapGap)) haveTap = false;
                }
            }
            else
            {
                bool tap = down && clean && k.time - downAt <= MaxHold && !MouseUsed();
                down = false;
                if (!tap) haveTap = false;
                else if (haveTap) { haveTap = false; fired(list); }
                else { haveTap = true; lastTap = k.time; }
            }
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }
}

// Takes Claude's button off the taskbar while its window is only open for a call, and puts it back.
static class TaskbarButton
{
    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")] class TaskbarList { }
    [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList { void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); }

    public static void Show(IntPtr window, bool show)
    {
        if (window == IntPtr.Zero) return;
        try
        {
            var bar = (ITaskbarList)new TaskbarList();
            bar.HrInit();
            if (show) bar.AddTab(window); else bar.DeleteTab(window);
            Marshal.ReleaseComObject(bar);
        }
        catch (Exception e) { Trace.WriteLine(e); }
    }
}

static class Focus2
{
    // Windows only lets the program that had the last input move focus. An unassigned key, which
    // no program reacts to, gives us that right; sharing the front window's input queue is the backup.
    public static bool Give(IntPtr target)
    {
        if (target == IntPtr.Zero || !Native.IsWindow(target)) return false;
        if (Native.GetForegroundWindow() == target) return true;
        Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
        Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
        if (Native.SetForegroundWindow(target) && Native.GetForegroundWindow() == target) return true;
        uint pid, front = Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid), me = Native.GetCurrentThreadId();
        bool joined = front != me && Native.AttachThreadInput(me, front, true);
        Native.SetForegroundWindow(target);
        if (joined) Native.AttachThreadInput(me, front, false);
        return Native.GetForegroundWindow() == target;
    }
}

// Claude raises its own window when a call starts or when it opens from the tray. For a while after
// a press, this puts the user straight back on their window and returns Claude to where it was.
// It follows the user between programs, and stands down if they bring Claude up themselves.
class FocusGuard
{
    IntPtr user;
    IntPtr claude;
    readonly IntPtr above;
    readonly bool wasAbove;
    readonly bool minimized, wasOpen;
    volatile bool stop;
    public volatile int Restores, Attempts;
    public volatile string Ended = "";

    // claude may be zero: the app is in the tray or not running, so its window isn't known yet.
    public static FocusGuard Begin(IntPtr claude, int ms)
    {
        IntPtr user = Native.GetForegroundWindow();
        if (user == IntPtr.Zero || ClaudeApp.Owns(user)) return null; // already in Claude
        var g = new FocusGuard(user, claude);
        new Thread(() => g.Run(ms)) { IsBackground = true }.Start();
        return g;
    }
    FocusGuard(IntPtr u, IntPtr c)
    {
        user = u; claude = c;
        wasOpen = c != IntPtr.Zero;
        minimized = wasOpen && Native.IsIconic(c);
        above = wasOpen ? Native.GetWindow(c, 3) : IntPtr.Zero; // the window just in front of Claude
        wasAbove = wasOpen && IsAbove(c, u);
    }
    public void Stop() { stop = true; }
    // Claude has the focus although the user didn't ask for it, and we couldn't give it back. Windows refuses
    // that when the user was in an administrator window.
    public static volatile bool Uninvited;

    // Set while Claude is only open for a call that started from the tray.
    public static volatile bool KeepMinimized;
    public static void Minimize()
    {
        IntPtr window = ClaudeApp.Window();
        if (window == IntPtr.Zero || ClaudeApp.Owns(Native.GetForegroundWindow())) return;
        KeepMinimized = true;
        Native.ShowWindowAsync(window, 7); // minimized, without taking focus
    }

    static volatile int standDowns;
    public static void StandDown() { standDowns++; KeepMinimized = false; } // the user asked to see Claude

    // While this is on, Windows refuses other programs that try to come to the front by themselves.
    // Clicks and Alt still work, and lift it.
    static void Lock()
    {
        Native.keybd_event(0xE8, 0, 0, UIntPtr.Zero); // an unassigned key: only the program with the last input may do this
        Native.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
        Native.LockSetForegroundWindow(1);
    }
    static void Unlock() { Native.LockSetForegroundWindow(2); }

    // The desktop and the taskbar: nothing can go behind the one, and the other is always on top.
    static bool IsShell(IntPtr h)
    {
        var name = new System.Text.StringBuilder(64);
        Native.GetClassName(h, name, 64);
        string n = name.ToString();
        return n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Shell_SecondaryTrayWnd";
    }
    static bool IsTopmost(IntPtr h) { return (Native.GetWindowLong(h, -20) & 8) != 0; }

    static bool IsAbove(IntPtr a, IntPtr b)
    {
        for (var h = Native.GetWindow(b, 3); h != IntPtr.Zero; h = Native.GetWindow(h, 3)) if (h == a) return true;
        return false;
    }

    static bool UserSwitching()
    {
        bool used = false;
        foreach (int k in new[] { 1, 2, 0x12, 0x5B, 0x5C }) if (Native.GetAsyncKeyState(k) != 0) used = true; // clicks, Alt, Windows key
        return used;
    }

    void Run(int ms)
    {
        Lock();
        try { Loop(ms); }
        finally
        {
            Unlock();
            Log.Write("guard: took focus back " + Restores + " times, put Claude behind " + Lowered + " times" + (Ended == "" ? "" : ", " + Ended));
        }
    }

    public volatile int Lowered;

    void Loop(int ms)
    {
        UserSwitching(); // forget earlier presses
        var clock = Stopwatch.StartNew();
        long lastInput = -10000, loweredAt = -10000;
        int from = standDowns;
        while (!stop && from == standDowns && clock.ElapsedMilliseconds < ms)
        {
            if (UserSwitching()) lastInput = clock.ElapsedMilliseconds;
            IntPtr now = Native.GetForegroundWindow();
            if (now != IntPtr.Zero && ClaudeApp.Owns(now))
            {
                // Claude in front right after a click, Alt or the Windows key means the user asked for it.
                if (clock.ElapsedMilliseconds - lastInput < 700) { Ended = "user switched"; KeepMinimized = Uninvited = false; return; }
                Restore(now);
            }
            else
            {
                if (now != IntPtr.Zero) user = now;
                // Claude can also cover the user's window without taking focus.
                if (claude == IntPtr.Zero) claude = ClaudeApp.Window();
                if (KeepMinimized && !minimized && claude != IntPtr.Zero && !Native.IsIconic(claude) && clock.ElapsedMilliseconds - lastInput >= 700) Native.ShowWindowAsync(claude, 7);
                if (claude != IntPtr.Zero && !wasAbove && !minimized && now != IntPtr.Zero && clock.ElapsedMilliseconds - lastInput >= 700
                    && Native.IsWindowVisible(claude) && !Native.IsIconic(claude) && clock.ElapsedMilliseconds - loweredAt > 200 && !IsShell(user) && IsAbove(claude, user))
                {
                    // Just behind, no move, size or focus. Going behind an always-on-top window would make Claude one too.
                    Native.SetWindowPos(claude, IsTopmost(user) ? new IntPtr(1) : user, 0, 0, 0, 0, 0x4013);
                    loweredAt = clock.ElapsedMilliseconds;
                    Lowered++;
                }
                if (minimized && !Native.IsIconic(claude)) Native.ShowWindowAsync(claude, 7);
            }
            Thread.Sleep(10);
        }
    }

    void Restore(IntPtr window)
    {
        if (!Native.IsWindow(user)) { stop = true; return; }
        Attempts++;
        Unlock();
        bool back = Focus2.Give(user);
        Lock();
        Uninvited = !back;
        if (!back) return; // try again on the next pass
        Restores++;
        if (minimized) Native.ShowWindowAsync(claude, 7);
        else if (KeepMinimized) Native.ShowWindowAsync(window, 7);
        else if (!wasOpen) Native.SetWindowPos(window, new IntPtr(1), 0, 0, 0, 0, 0x4013); // behind everything, no move, size or focus
        else if (above != IntPtr.Zero && Native.IsWindow(above)) Native.SetWindowPos(claude, above, 0, 0, 0, 0, 0x4013);
    }
}

// Push to talk: tells when the chosen key is being held by itself. Only listens during a call.
class HoldKey
{
    const int Delay = 150, Tail = 250; // skip quick taps; don't clip the end of the last word
    readonly Native.HookProc proc;
    readonly Action<bool> changed;
    readonly System.Windows.Forms.Timer wait = new System.Windows.Forms.Timer(), tail = new System.Windows.Forms.Timer();
    IntPtr hook;
    bool down, talking;

    public HoldKey(Action<bool> onChange)
    {
        changed = onChange;
        proc = Hook;
        wait.Interval = Delay; tail.Interval = Tail;
        wait.Tick += delegate { wait.Stop(); if (down) Set(true); };
        tail.Tick += delegate { tail.Stop(); Set(false); };
    }
    public bool Active { get { return hook != IntPtr.Zero; } }
    public void Start() { if (!Active) { down = false; hook = Native.SetWindowsHookEx(13, proc, Native.GetModuleHandle(null), 0); } }
    public void Stop()
    {
        if (Active) Native.UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero; down = false; wait.Stop(); tail.Stop(); Set(false);
    }
    // Windows doesn't report every release, for example while its lock screen is up. Never stay open because of that.
    public void Check() { if (down && Native.GetAsyncKeyState(Config.TalkKey) >= 0) Release(Tail); }

    void Set(bool on) { if (talking != on) { talking = on; changed(on); } }
    void Release(int after)
    {
        down = false;
        wait.Stop();
        if (!talking) return;
        if (after == 0) { tail.Stop(); Set(false); } else tail.Start();
    }
    IntPtr Hook(int code, IntPtr w, IntPtr l)
    {
        if (code >= 0)
        {
            var k = (Native.KeyInfo)Marshal.PtrToStructure(l, typeof(Native.KeyInfo));
            bool isDown = (int)w == 0x100 || (int)w == 0x104;
            if (k.scan == 0x21D || k.vk == 0xE8) { } // the extra Ctrl of AltGr, and our own unassigned key
            else if (k.vk != Config.TalkKey) { if (isDown && down) Release(0); } // a shortcut such as Ctrl+C, not talking
            else if (!isDown) Release(Tail);
            else if (!down) { down = true; tail.Stop(); if (!talking) wait.Start(); }
        }
        return Native.CallNextHookEx(hook, code, w, l);
    }
}

// Finds and presses buttons in the Claude app's window, wherever that window is.
static class ClaudeApp
{
    static readonly string[] StartNames = { "Talk to Claude", "Use voice mode", "Start voice mode", "Voice mode", "Start voice chat" };
    public static readonly string[] EndNames = { "End call", "End voice mode", "Stop voice mode" };
    public static readonly string[] MuteNames = { "Turn off microphone" };
    public static readonly string[] UnmuteNames = { "Turn on microphone" };
    public static string[] Start { get { return StartNames; } }

    public static bool WindowFound;

    static uint knownPid;
    public static bool Owns(IntPtr window)
    {
        uint pid;
        Native.GetWindowThreadProcessId(window, out pid);
        if (pid == 0) return false;
        if (pid == knownPid) return true;
        try
        {
            using (var p = Process.GetProcessById((int)pid))
                if (!p.ProcessName.Equals("claude", StringComparison.OrdinalIgnoreCase)) return false;
        }
        catch (ArgumentException) { return false; }
        knownPid = pid;
        return true;
    }

    // Claude's main window, if it is on screen.
    public static IntPtr Window()
    {
        IntPtr found = IntPtr.Zero;
        Native.EnumWindows((h, l) =>
        {
            if (!Native.IsWindowVisible(h) || Native.GetWindowTextLength(h) == 0) return true;
            var name = new System.Text.StringBuilder(64);
            Native.GetClassName(h, name, 64);
            if (name.ToString() != "Chrome_WidgetWin_1" || !Owns(h)) return true;
            found = h;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    // While Claude is fully covered by other windows, it stops updating what it reports about its controls.
    // Asking it to scroll one of its buttons into view, where it already is, makes it catch up.
    static AutomationElement nudge;
    static DateTime nudgedAt;
    static void Nudge()
    {
        var b = nudge;
        if (b == null || (DateTime.UtcNow - nudgedAt).TotalMilliseconds < 300) return;
        nudgedAt = DateTime.UtcNow;
        try
        {
            object p;
            if (b.TryGetCurrentPattern(ScrollItemPattern.Pattern, out p)) ((ScrollItemPattern)p).ScrollIntoView();
        }
        catch (Exception e) { nudge = null; Trace.WriteLine(e); } // the button is gone; the next one found takes over
    }

    // For decisions that need the current state: nudge and give Claude a moment.
    public static void Refresh()
    {
        if (Owns(Native.GetForegroundWindow())) return;
        for (int i = 0; i < 2; i++)
        {
            if (nudge == null && Find(Start) == null && Find(MuteNames) == null && Find(UnmuteNames) == null) Find(EndNames);
            nudgedAt = DateTime.MinValue;
            Nudge();
            Thread.Sleep(200);
        }
    }

    public static AutomationElement Find(string[] names)
    {
        var hit = Find(names, ControlType.Button);
        if (hit != null) nudge = hit;
        Nudge();
        return hit;
    }
    static AutomationElement Find(string[] names, ControlType type)
    {
        bool seen = false;
        foreach (AutomationElement win in AutomationElement.RootElement.FindAll(TreeScope.Children,
                 new PropertyCondition(AutomationElement.ClassNameProperty, "Chrome_WidgetWin_1")))
        {
            try
            {
                using (var p = Process.GetProcessById(win.Current.ProcessId))
                {
                    if (!p.ProcessName.Equals("claude", StringComparison.OrdinalIgnoreCase)) continue;
                }
                seen = WindowFound = true;
                foreach (string n in names)
                {
                    var hit = win.FindFirst(TreeScope.Descendants, new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, type),
                        new PropertyCondition(AutomationElement.NameProperty, n)));
                    if (hit != null) return hit;
                }
            }
            catch (ElementNotAvailableException) { }
            catch (ArgumentException) { }
        }
        WindowFound = seen;
        return null;
    }

    public static bool Press(string[] names, int guardMs = 1500)
    {
        var b = Find(names);
        if (b == null || !b.Current.IsEnabled) return false;
        FocusGuard.Begin(new IntPtr(TopWindow(b)), guardMs);
        object how;
        if (b.TryGetCurrentPattern(InvokePattern.Pattern, out how)) ((InvokePattern)how).Invoke();
        else if (b.TryGetCurrentPattern(TogglePattern.Pattern, out how)) ((TogglePattern)how).Toggle(); // the microphone on Claude's call bar
        else return false;
        return true;
    }

    // The address of the page Claude is showing, such as https://claude.ai/epitaxy/local_...
    public static string Page(out IntPtr window)
    {
        window = IntPtr.Zero;
        foreach (AutomationElement win in AutomationElement.RootElement.FindAll(TreeScope.Children,
                 new PropertyCondition(AutomationElement.ClassNameProperty, "Chrome_WidgetWin_1")))
        {
            try
            {
                using (var p = Process.GetProcessById(win.Current.ProcessId))
                    if (!p.ProcessName.Equals("claude", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (AutomationElement doc in win.FindAll(TreeScope.Descendants,
                         new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)))
                {
                    object v;
                    if (!doc.TryGetCurrentPattern(ValuePattern.Pattern, out v)) continue;
                    string url = ((ValuePattern)v).Current.Value ?? "";
                    if (!url.StartsWith("https://claude.ai/")) continue;
                    window = new IntPtr(win.Current.NativeWindowHandle);
                    return url;
                }
            }
            catch (ElementNotAvailableException) { }
            catch (ArgumentException) { }
        }
        return "";
    }

    // Is a call on? The microphone decides. Claude's buttons, as seen from here, can stay out of date
    // for a long time: "Talk to Claude" was still on offer half a minute into a call.
    public static bool CallLive() { return Mic.InUse() ?? Find(EndNames) != null; }

    // For the log: what each signal says.
    public static string Signals()
    {
        var start = Find(Start);
        string offer = "missing";
        try { if (start != null) offer = start.Current.IsEnabled ? "enabled" : "disabled"; } catch (ElementNotAvailableException) { }
        return "mic " + (Mic.InUse() == true ? "in use" : "idle") + ", end button " + (Find(EndNames) != null ? "seen" : "missing") + ", start button " + offer;
    }

    // Claude has two microphone buttons. The one in the message box changes its name when muted. The one on
    // the call bar keeps the name "Turn off microphone" and is shown as pressed in. Null if neither is found.
    public static bool? IsMuted()
    {
        var off = Find(MuteNames);
        if (off != null)
        {
            object t;
            return off.TryGetCurrentPattern(TogglePattern.Pattern, out t) && ((TogglePattern)t).Current.ToggleState == ToggleState.On;
        }
        return Find(UnmuteNames) != null ? true : (bool?)null;
    }

    // Uses Claude's own mute, and returns true only once Claude shows the wanted state.
    public static bool SetMuted(bool want) { return SetMuted(want, () => false); }
    public static bool SetMuted(bool want, Func<bool> changedMind)
    {
        Refresh();
        bool? now = IsMuted();
        if (now == want) return true;
        if (now == null || !Press(now.Value && Find(UnmuteNames) != null ? UnmuteNames : MuteNames)) return false;
        // Claude can be slow to react. Don't press again too soon, or the second press undoes the first.
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 6000 && !changedMind()) { Thread.Sleep(50); if (IsMuted() == want) return true; }
        return false;
    }
    public static bool SetMutedFresh(bool want) { return RunFresh(want ? "--mute" : "--unmute"); }

    // The session the call is with. Null if Claude doesn't say.
    public static Session CallSession()
    {
        // From any other session, Claude shows its own call bar with a link such as "My session Open session".
        var bar = Find(new[] { "Voice call" }, ControlType.Group);
        if (bar != null)
        {
            var link = bar.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink));
            string name = link == null ? "" : link.Current.Name ?? "";
            const string tail = " Open session";
            if (name.EndsWith(tail)) name = name.Substring(0, name.Length - tail.Length);
            if (name == "") return null;
            return Sessions.Load().Find(s => s.Title == name) ?? new Session { Id = "", Title = name, Folder = "" };
        }
        if (Find(new[] { "Voice mode" }, ControlType.Group) == null) return null;
        IntPtr window;
        string page = Page(out window);
        return page == "" ? null : Sessions.Load().Find(s => page.Contains(s.Id));
    }

    // Brings Claude to the front on the given session, because the user asked to see it.
    public static void Visit(Session s)
    {
        FocusGuard.StandDown();
        Launch(s != null && s.Id != "" ? "claude://claude.ai/epitaxy/" + s.Id : @"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude");
        for (int i = 0; i < 10; i++)
        {
            Thread.Sleep(150);
            if (Owns(Native.GetForegroundWindow())) return;
        }
        IntPtr window;
        Page(out window);
        if (window == IntPtr.Zero) return;
        if (Native.IsIconic(window)) Native.ShowWindowAsync(window, 9);
        Focus2.Give(window);
    }

    // Presses End from a fresh copy of this program, which sees Claude's buttons anew.
    public static bool PressEndFresh() { return RunFresh("--press-end"); }
    static bool RunFresh(string arg)
    {
        using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, arg) { UseShellExecute = false }))
            return p.WaitForExit(9000) && p.ExitCode == 0;
    }

    // Shows a session in Claude and waits until it is really the one on screen.
    public static bool Open(Session s)
    {
        IntPtr window;
        string page = "";
        // A window that is open but slow to answer gets a moment; no window at all means the tray, or not running.
        for (int i = 0; i < 5; i++)
        {
            page = Page(out window);
            if (page != "" || Find(Start) == null && !WindowFound) break;
            Thread.Sleep(300);
        }
        if (Shows(page, s)) return true;
        Page(out window);
        bool closed = window == IntPtr.Zero;
        FocusGuard.Begin(window, closed ? 60000 : 20000);
        string link = s.IsNew ? "claude://code/new" : "claude://claude.ai/epitaxy/" + s.Id;
        Launch(link);
        int tries = closed ? 200 : 40; // Claude may need to start from scratch
        for (int i = 1; i <= tries; i++)
        {
            Thread.Sleep(250);
            page = Page(out window);
            if (Shows(page, s)) { Thread.Sleep(500); return true; } // let its buttons settle
            if (closed && i == 32 && page == "") Launch(@"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude"); // the link alone didn't open a window
            if (closed && i % 48 == 0 && page != "") Launch(link); // open now, but on another page
        }
        return false;
    }
    // The same as clicking the window's X, which leaves Claude running in the tray.
    public static void CloseToTray()
    {
        IntPtr window;
        Page(out window);
        if (window != IntPtr.Zero && !Owns(Native.GetForegroundWindow())) Native.PostMessage(window, 0x10, IntPtr.Zero, IntPtr.Zero);
    }
    // Brings Claude's window back behind the user's, so its End button can be pressed.
    public static void Reopen(Session s)
    {
        IntPtr window;
        Page(out window);
        FocusGuard.Begin(window, 8000);
        Launch(s != null && s.Id != "" ? "claude://claude.ai/epitaxy/" + s.Id : @"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude");
    }
    static void Launch(string what)
    {
        using (Process.Start(new ProcessStartInfo(what) { UseShellExecute = true })) { }
    }
    static bool Shows(string page, Session s)
    {
        return s.IsNew ? (page.Contains("/epitaxy") || page.Contains("/code")) && !page.Contains("/local_") && !page.Contains("/session_") : page.Contains(s.Id);
    }

    static int TopWindow(AutomationElement e)
    {
        try
        {
            var walker = TreeWalker.ControlViewWalker;
            var root = AutomationElement.RootElement;
            for (var p = walker.GetParent(e); p != null && p != root; p = walker.GetParent(p)) e = p;
            return e.Current.NativeWindowHandle;
        }
        catch (ElementNotAvailableException) { return 0; }
    }
}

// Smooth-edged pill shapes, and the call that puts a see-through picture on screen.
static class Shapes
{
    public static GraphicsPath Path(RectangleF r)
    {
        float d = Math.Min(r.Width, r.Height);
        var p = new GraphicsPath();
        if (r.Width <= r.Height) { p.AddArc(r.X, r.Y, d, d, 180, 180); p.AddArc(r.X, r.Bottom - d, d, d, 0, 180); }
        else { p.AddArc(r.X, r.Y, d, d, 90, 180); p.AddArc(r.Right - d, r.Y, d, d, 270, 180); }
        p.CloseFigure();
        return p;
    }
    public static void Pill(Graphics g, RectangleF r, Color c)
    {
        using (var p = Path(r)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
    }
    public static void Panel(Graphics g, RectangleF r, float curve, Color fill, Color line, float width)
    {
        r.Inflate(-width / 2, -width / 2);
        float d = (curve - width / 2) * 2;
        using (var p = new GraphicsPath())
        {
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            using (var b = new SolidBrush(fill)) g.FillPath(b, p);
            if (width > 0) using (var pen = new Pen(line, width)) g.DrawPath(pen, p);
        }
    }
    public static void Outline(Graphics g, RectangleF r, Color c, float width)
    {
        r.Inflate(-width / 2, -width / 2);
        using (var p = Path(r)) using (var pen = new Pen(c, width)) g.DrawPath(pen, p);
    }

    [StructLayout(LayoutKind.Sequential)] struct Pt { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr screen, IntPtr pos, ref Pt size, IntPtr src, ref Pt srcPos, int key, ref Blend b, int flags);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);

    public static void Show(IntPtr window, Bitmap b)
    {
        IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bits = b.GetHbitmap(Color.FromArgb(0)), old = SelectObject(dc, bits);
        try
        {
            var size = new Pt { X = b.Width, Y = b.Height };
            var from = new Pt();
            var blend = new Blend { Alpha = 255, Format = 1 };
            UpdateLayeredWindow(window, screen, IntPtr.Zero, ref size, dc, ref from, 0, ref blend, 2);
        }
        finally { SelectObject(dc, old); DeleteObject(bits); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen); }
    }
}

// A short list of what the helper did and when, for finding problems. No speech, titles or keys.
static class Log
{
    static readonly string file = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\CtrlSquared\log.txt");
    public static void Write(string what)
    {
        try
        {
            lock (file)
            {
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
                if (System.IO.File.Exists(file) && new System.IO.FileInfo(file).Length > 100000) System.IO.File.Delete(file);
                System.IO.File.AppendAllText(file, DateTime.Now.ToString("MM-dd HH:mm:ss.f ") + what + Environment.NewLine);
            }
        }
        catch (System.IO.IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

// Makes sure Claude is never left muted if this program disappears. A second, hidden copy of it sleeps until
// the first one is gone, however that happens, and then opens the microphone. Started the first time it is closed.
static class SafetyNet
{
    static Process net;
    public static void Start()
    {
        try
        {
            if (net != null && !net.HasExited) return;
            net = Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--safety-net " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
        }
        catch (Exception e) { Trace.WriteLine(e); }
    }
    public static void Wait(int pid)
    {
        try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { } // already gone
        bool closed = Mic.Describe().EndsWith("ON");
        Mic.SetClosed(false);
        if (closed) Log.Write("safety net: opened the microphone after the program was gone");
    }
    // Errors in this program itself: open the microphone before going down.
    public static void CatchErrors()
    {
        AppDomain.CurrentDomain.UnhandledException += (o, e) =>
        {
            Mic.SetClosed(false);
            Log.Write("crashed: " + e.ExceptionObject.GetType().Name);
        };
    }
}

// Windows hides key presses from normal programs while a program running as administrator is in front.
static class AdminWindow
{
    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("advapi32.dll")] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] static extern bool GetTokenInformation(IntPtr token, int what, out int value, int size, out int used);

    static uint lastPid;
    static bool last;
    static readonly bool weAre = Elevated((uint)Process.GetCurrentProcess().Id);

    public static bool InFront()
    {
        uint pid;
        IntPtr front = Native.GetForegroundWindow();
        if (weAre || front == IntPtr.Zero) return false;
        Native.GetWindowThreadProcessId(front, out pid);
        if (pid != lastPid) { last = pid != 0 && Elevated(pid); lastPid = pid; }
        return last;
    }
    static bool Elevated(uint pid)
    {
        IntPtr process = OpenProcess(0x1000, false, pid), token;
        if (process == IntPtr.Zero) return false;
        int yes = 0, used;
        if (OpenProcessToken(process, 8, out token)) { GetTokenInformation(token, 20, out yes, 4, out used); CloseHandle(token); }
        CloseHandle(process);
        return yes != 0;
    }
}

// A short explanation next to the call bar, in the same style. Never takes the focus or the mouse.
class Note : Form
{
    static readonly Font font = new Font("Segoe UI", 9.75f);
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x20 | 0x8; return c; } }
    public Note() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; }

    public static Bitmap Draw(string text)
    {
        int wide = Ui.S(270), pad = Ui.S(12);
        SizeF size;
        using (var one = new Bitmap(1, 1)) using (var g = Graphics.FromImage(one)) { g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; size = g.MeasureString(text, font, wide, StringFormat.GenericTypographic); }
        var b = new Bitmap((int)Math.Ceiling(size.Width) + pad * 2 + Ui.S(4), (int)Math.Ceiling(size.Height) + pad * 2, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b)) using (var ink = new SolidBrush(Color.FromArgb(240, 240, 240)))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            Shapes.Panel(g, new RectangleF(0, 0, b.Width, b.Height), Ui.S(10), Color.FromArgb(48, 48, 48), Color.FromArgb(40, 255, 255, 255), Ui.S(1));
            g.DrawString(text, font, ink, new RectangleF(pad, pad, wide, size.Height + 4), StringFormat.GenericTypographic);
        }
        return b;
    }
    public void ShowBy(Rectangle bar, Rectangle screen, string text)
    {
        using (var b = Draw(text))
        {
            int top = bar.Top - b.Height - Ui.S(8);
            if (top < screen.Top) top = bar.Bottom + Ui.S(8);
            Bounds = new Rectangle(Math.Min(bar.Left, screen.Right - b.Width), top, b.Width, b.Height);
            Shapes.Show(Handle, b);
        }
        if (!Visible) Show();
    }
}

class Popup : Form
{
    // Modelled on the call bar that Claude shows inside its own window: status, session, microphone, end.
    static readonly int Tall = Ui.S(40), Pad = Ui.S(16), Chip = Ui.S(28), ChipTop = (Tall - Chip) / 2;
    static readonly Color Ink = Color.FromArgb(240, 240, 240);
    readonly Font font = new Font("Segoe UI", 10.5f);
    Rectangle nameBox, muteBox, endBox;
    string sessionName = "";
    bool wanted;                 // there is something to show, even if it is hidden while Claude is in front
    int claudeInFront;           // how many checks in a row
    volatile bool speaking;
    Rectangle screenArea;
    readonly System.Windows.Forms.Timer frontTimer = new System.Windows.Forms.Timer();
    string message = "";
    Color dot = Ink;
    bool controls;
    volatile bool muted;         // what Claude last confirmed
    volatile bool wantMuted;     // what the user asked for; "Muting..." shows until Claude confirms
    volatile int muteVersion;    // goes up with every press
    volatile bool settling;      // Claude's own button is still catching up
    readonly AutoResetEvent muteChanged = new AutoResetEvent(false), talkChanged = new AutoResetEvent(false);
    readonly HoldKey talk;
    volatile bool holding;       // push to talk: the key is held
    volatile bool openMic;       // push to talk: the mute key has opened the microphone until it is pressed again
    volatile bool quietMuted;    // muted by us, without Claude's button
    volatile bool dictating;     // Claude is taking dictation, so the microphone has to stay open meanwhile
    volatile bool weMutedClaude; // push to talk is holding Claude's own button muted
    bool wasSilent = true;
    DateTime waitUntil;          // after Claude didn't react, don't keep pressing its button
    int hover; // 0 none, 1 mute, 2 end, 3 session, 4 info
    bool adminInFront;           // our keys don't work in the window the user is in
    Rectangle infoBox;
    readonly Note note = new Note();
    readonly object gate = new object();
    readonly DoubleTap tap;
    SettingsWindow settings;
    Picker picker;
    bool muteKeyOn;
    readonly NotifyIcon tray = new NotifyIcon();
    readonly System.Windows.Forms.Timer hideTimer = new System.Windows.Forms.Timer();
    volatile bool inCall, closing;
    DateTime endedAt, callSince;
    volatile Session current;
    DateTime sessionAt;
    volatile bool backToTray; // Claude was opened just for this call
    int busy;

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80000 | 0x80 | 0x8; return c; } // no-activate, layered, tool window, topmost
    }

    readonly bool live; // false only for drawing pictures, see tools/Check.cs
    public Popup(bool live)
    {
        this.live = live;
        Text = "Ctrl\u00B2 call bar";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        Size = new Size(Ui.S(300), Tall);

        hideTimer.Tick += delegate { hideTimer.Stop(); wanted = false; Hide(); };
        frontTimer.Interval = 150;
        frontTimer.Tick += delegate { FollowFront(); };
        if (live) frontTimer.Start();
        Theme.Load(Theme.WindowsIsDark());
        var menu = new ContextMenuStrip();
        Theme.Style(menu);
        menu.Opening += delegate { Theme.Load(Theme.WindowsIsDark()); };
        menu.Items.Add("Settings...", null, delegate { OpenSettings(); });
        menu.Items.Add("Start a call", null, delegate { RequestCall(false); });
        menu.Items.Add("Choose a session...", null, delegate { RequestCall(true); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, delegate { Application.Exit(); });
        tray.Icon = Ui.Icon(SystemInformation.SmallIconSize.Width);
        tray.MouseClick += (o, e) => { if (e.Button == MouseButtons.Left) OpenSettings(); };
        tray.ContextMenuStrip = menu;
        tray.Visible = live;

        var h = Handle; // created now so other threads can post to it
        if (!live) return;
        tap = new DoubleTap(list => BeginInvoke((Action)delegate { OnShortcut(list); }));
        TaskbarButton.Show(ClaudeApp.Window(), true); // in case the last run was cut short during a call
        ApplyShortcut();
        Application.ApplicationExit += delegate { closing = true; Mic.SetClosed(false); if (buttonHidden) TaskbarButton.Show(ClaudeApp.Window(), true); tap.Stop(); tray.Dispose(); };
        talk = new HoldKey(held => { holding = held; TalkChanged(); });
        new Thread(TalkWorker) { IsBackground = true }.Start();
        var watcher = new Thread(Watch) { IsBackground = true };
        watcher.Start();
        new Thread(Listen) { IsBackground = true }.Start();
        new Thread(MuteWorker) { IsBackground = true }.Start();
        Work(delegate
        {
            Mic.SetClosed(false); // in case the last run was cut short during push to talk
            if (ClaudeApp.CallLive()) { Log.Write("started during a call"); ShowCall(); }
        });
        ThreadPool.QueueUserWorkItem(delegate { try { Sessions.Load(); } catch (Exception e) { Trace.WriteLine(e); } }); // so the first list opens fast
    }

    int HitTest(Point p) { return !controls ? 0 : muteBox.Contains(p) ? 1 : endBox.Contains(p) ? 2 : nameBox.Contains(p) ? 3 : infoBox.Contains(p) ? 4 : 0; }

    bool dragging, pressed;
    Point pressedAt, dragCenter, grip;
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        pressed = true;
        pressedAt = Cursor.Position;
        grip = new Point(Left + Width / 2 - pressedAt.X, Top + Height / 2 - pressedAt.Y);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Point at = Cursor.Position;
        // A small wobble while clicking isn't a drag.
        if (pressed && !dragging && (Math.Abs(at.X - pressedAt.X) > Ui.S(5) || Math.Abs(at.Y - pressedAt.Y) > Ui.S(5))) { dragging = true; hover = 0; Explain(); Cursor = Cursors.SizeAll; }
        if (dragging) { DragTo(at); return; }
        int now = HitTest(e.Location);
        Cursor = now == 0 ? Cursors.SizeAll : now == 4 ? Cursors.Help : Cursors.Hand;
        if (now != hover) { hover = now; Render(); Explain(); }
    }
    void DragTo(Point at)
    {
        screenArea = Screen.FromPoint(at).WorkingArea;
        dragCenter = new Point(at.X + grip.X, at.Y + grip.Y);
        Render();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!pressed || e.Button != MouseButtons.Left) return;
        pressed = false;
        if (!dragging)
        {
            int hit = HitTest(e.Location);
            if (hit != 0 && hit == HitTest(PointToClient(pressedAt))) Press(hit);
            return;
        }
        DragTo(Cursor.Position);
        Config.BarX = (Left + Width / 2 - screenArea.Left) * 1000 / screenArea.Width;
        Config.BarY = (Top + Height / 2 - screenArea.Top) * 1000 / screenArea.Height;
        Config.BarMoved = true;
        Config.Save();
        dragging = false;
        if (settings != null && settings.Visible) settings.Reload();
    }
    // The position was changed in the panel.
    public void MoveBar() { if (wanted && Visible) Render(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hover != 0) { hover = 0; Render(); Explain(); } }
    void Explain()
    {
        if (hover == 4 && Visible) note.ShowBy(Bounds, screenArea, AdminText);
        else if (note.Visible) note.Hide();
    }
    public string AdminText
    {
        get
        {
            return "This window runs as administrator, so Windows hides your key presses from Ctrl\u00B2. "
                + (muteKeyOn ? Keyed + " and the buttons on this bar still work here." : "The buttons on this bar still work here.");
        }
    }
    static string Keyed { get { return Config.ComboName(Config.MuteCombo).Replace(" ", ""); } }
    void Press(int hit)
    {
        if (hit == 1) ToggleMute(); else if (hit == 2) Work(EndCall);
        else if (hit == 3) { var s = current; ThreadPool.QueueUserWorkItem(delegate { try { ClaudeApp.Visit(s); } catch (Exception x) { Trace.WriteLine(x); } }); }
    }

    string[] CallTexts { get { return new[] { "Claude is speaking", "Listening to you", MutedText, HoldText, PressText, DictationText }; } }
    string PressText { get { return muteKeyOn ? "Press " + Keyed + " to talk" : "Click the mic to talk"; } } // in administrator windows
    const string DictationText = "Dictating";
    static string HoldText { get { return "Hold " + Config.TalkName + " to talk"; } }
    static bool PushToTalk { get { return Config.On && Config.PushToTalk; } }
    bool Waiting { get { return inCall && PushToTalk && !holding && !openMic; } } // for the talk key
    bool MicClosed { get { return inCall && Config.SilentMute && (PushToTalk ? Waiting : quietMuted); } }
    const string MutedText = "You\u2019re muted";
    static readonly Color MutedBlue = Color.FromArgb(106, 171, 241), MutedBack = Color.FromArgb(44, 62, 84);

    int Measure(Graphics g, string t) { return (int)Math.Ceiling(g.MeasureString(t, font, 2000, StringFormat.GenericTypographic).Width) + 1; }

    // Works out where everything goes, and keeps the bar centered as its width changes.
    void Arrange()
    {
        int x = Pad + Ui.S(26), width;
        using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b))
        {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            nameBox = muteBox = endBox = infoBox = Rectangle.Empty;
            if (controls && adminInFront) infoBox = new Rectangle(Pad + Ui.S(8) - Chip / 2, ChipTop, Chip, Chip);
            if (!controls) width = x + Measure(g, message) + Pad;
            else
            {
                int status = Measure(g, message);
                foreach (string t in CallTexts) if (PushToTalk || t != HoldText && t != PressText) status = Math.Max(status, Measure(g, t)); // so it doesn't jump as the status changes
                x += status + Ui.S(20);
                if (sessionName != "")
                {
                    int name = Math.Min(Measure(g, sessionName), Ui.S(220));
                    nameBox = new Rectangle(x, ChipTop, Ui.S(8) + name + Ui.S(6) + Ui.S(16) + Ui.S(8), Chip);
                    x = nameBox.Right + Ui.S(6);
                }
                muteBox = new Rectangle(x, ChipTop, Chip, Chip);
                endBox = new Rectangle(muteBox.Right + Ui.S(8), ChipTop, Ui.S(8) + Ui.S(13) + Ui.S(8) + Measure(g, "End call") + Ui.S(8), Chip);
                width = endBox.Right + Ui.S(6);
            }
        }
        if (screenArea.IsEmpty) screenArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        int left = screenArea.Left + (screenArea.Width - width) / 2, top = Config.PopupAtTop ? screenArea.Top + Ui.S(24) : screenArea.Bottom - Tall - Ui.S(24);
        if (dragging) { left = dragCenter.X - width / 2; top = dragCenter.Y - Tall / 2; }
        else if (Config.BarMoved)
        {
            left = screenArea.Left + screenArea.Width * Config.BarX / 1000 - width / 2;
            top = screenArea.Top + screenArea.Height * Config.BarY / 1000 - Tall / 2;
        }
        left = Math.Max(screenArea.Left, Math.Min(screenArea.Right - width, left)); // never off the screen
        top = Math.Max(screenArea.Top, Math.Min(screenArea.Bottom - Tall, top));
        var bounds = new Rectangle(left, top, width, Tall);
        if (Bounds != bounds) Bounds = bounds;
    }

    public Bitmap Draw()
    {
        var b = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b))
        using (var ink = new SolidBrush(Ink))
        using (var text = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
        {
            text.FormatFlags |= StringFormatFlags.NoWrap;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int bar = 255 - 255 * Config.Transparency / 100; // text and icons stay solid so they can be read
            Shapes.Panel(g, new RectangleF(0, 0, Width, Height), Ui.S(12), Color.FromArgb(bar, 48, 48, 48), Color.FromArgb(26, 255, 255, 255), Ui.S(1));
            float mid = Height / 2f;

            if (!infoBox.IsEmpty)
            {
                // A circled i: point at it to find out more.
                var amber = Color.FromArgb(239, 181, 74);
                if (hover == 4) Shapes.Panel(g, infoBox, Ui.S(8), Color.FromArgb(30, 255, 255, 255), Color.Empty, 0);
                float ix = infoBox.X + infoBox.Width / 2f, k = Ui.S(16) / 16f;
                using (var pen = new Pen(amber, 1.4f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                using (var fill = new SolidBrush(amber))
                {
                    g.DrawEllipse(pen, ix - 7 * k, mid - 7 * k, 14 * k, 14 * k);
                    g.DrawLine(pen, ix, mid - 0.4f * k, ix, mid + 3.4f * k);
                    g.FillEllipse(fill, ix - 1 * k, mid - 4.4f * k, 2 * k, 2 * k);
                }
            }
            else using (var wave = new SolidBrush(dot))
            {
                float[] tall = { 2, 6, 14, 8, 3 };
                for (int i = 0; i < tall.Length; i++)
                {
                    float h = Ui.S(10) / 10f * tall[i], w = Ui.S(10) * 0.17f;
                    using (var p = Shapes.Path(new RectangleF(Pad + i * Ui.S(10) * 0.34f, mid - h / 2, w, h))) g.FillPath(wave, p);
                }
            }
            int x = Pad + Ui.S(26);
            g.DrawString(message, font, ink, new RectangleF(x, 0, Width - x, Height), text);
            if (!controls) return b;

            bool off = !dictating && (muted || MicClosed);
            if (off) Shapes.Panel(g, muteBox, Ui.S(8), MutedBack, Color.Empty, 0);
            Rectangle lit = hover == 1 ? muteBox : hover == 2 ? endBox : hover == 3 ? nameBox : Rectangle.Empty;
            if (!lit.IsEmpty) Shapes.Panel(g, lit, Ui.S(8), Color.FromArgb(30, 255, 255, 255), Color.Empty, 0);
            using (var pen = new Pen(Ink, Ui.S(10) * 0.14f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                float u = Ui.S(16) / 16f;
                if (!nameBox.IsEmpty)
                {
                    float ax = nameBox.Right - Ui.S(8) - 14 * u;
                    g.DrawString(sessionName, font, ink, new RectangleF(nameBox.X + Ui.S(8), 0, ax - Ui.S(6) - nameBox.X - Ui.S(8) + 2, Height), text);
                    g.DrawLine(pen, ax, mid, ax + 13 * u, mid);
                    g.DrawLines(pen, new[] { new PointF(ax + 8 * u, mid - 5 * u), new PointF(ax + 13 * u, mid), new PointF(ax + 8 * u, mid + 5 * u) });
                }
                // Microphone, crossed out while muted
                float cx = muteBox.X + muteBox.Width / 2f;
                var old = pen.Color;
                if (off) pen.Color = MutedBlue;
                using (var p = Shapes.Path(new RectangleF(cx - 2.8f * u, mid - 7.5f * u, 5.6f * u, 10 * u))) g.DrawPath(pen, p);
                g.DrawArc(pen, cx - 5.5f * u, mid - 6 * u, 11 * u, 11 * u, 15, 150);
                g.DrawLine(pen, cx, mid + 5 * u, cx, mid + 7.5f * u);
                if (off) g.DrawLine(pen, cx - 7 * u, mid - 7 * u, cx + 7 * u, mid + 7 * u);
                pen.Color = old;
            }
            float sq = Ui.S(12);
            Shapes.Panel(g, new RectangleF(endBox.X + Ui.S(8), mid - sq / 2, sq, sq), Ui.S(10) * 0.25f, Ink, Color.Empty, 0);
            g.DrawString("End call", font, ink, new RectangleF(endBox.X + Ui.S(29), 0, endBox.Right - endBox.X - Ui.S(29), Height), text);
        }
        return b;
    }

    // Inside Claude its own controls are on screen, so ours step aside and return in other programs.
    void FollowFront()
    {
        claudeInFront = ClaudeApp.Owns(Native.GetForegroundWindow()) ? claudeInFront + 1 : 0;
        FollowTaskbar();
        bool listen = inCall && PushToTalk;
        if (listen != talk.Active) { quietMuted = false; if (listen) talk.Start(); else { talk.Stop(); openMic = false; } TalkChanged(); }
        if (wasSilent != Config.SilentMute) { wasSilent = Config.SilentMute; quietMuted = false; TalkChanged(); } // changed in the panel
        talk.Check();
        FollowMethod();
        bool admin = AdminWindow.InFront();
        if (admin != adminInFront)
        {
            adminInFront = admin;
            if (inCall && controls) { if (Array.IndexOf(CallTexts, message) >= 0) message = CallText(); if (Visible) Render(); Explain(); }
        }
        if (FocusGuard.Uninvited && (claudeInFront == 0 || ClickedClaude())) FocusGuard.Uninvited = false;
        bool aside = claudeInFront >= 2 && !FocusGuard.Uninvited && (controls || message == "Call ended");
        if (aside) { if (Visible) { Hide(); hover = 0; Explain(); } }
        else if (wanted && !Visible) Appear();
    }

    bool buttonHidden;
    int taskbarTick;
    void FollowTaskbar()
    {
        if (claudeInFront >= 2) FocusGuard.KeepMinimized = false; // the user opened Claude: it's a normal window again
        if (FocusGuard.KeepMinimized)
        {
            if (taskbarTick++ % 5 != 0) return; // Windows can bring the button back, so repeat now and then
            IntPtr window = ClaudeApp.Window();
            if (window == IntPtr.Zero) return;
            TaskbarButton.Show(window, false);
            buttonHidden = true;
        }
        else if (buttonHidden) { buttonHidden = false; taskbarTick = 0; TaskbarButton.Show(ClaudeApp.Window(), true); } // nothing to do once it is in the tray
    }

    static bool ClickedClaude()
    {
        return Native.GetAsyncKeyState(1) < 0 && ClaudeApp.Owns(Native.WindowFromPoint(Cursor.Position));
    }

    void Appear()
    {
        screenArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        Render();
        Show();
    }

    // Keeps the status in step with the sound coming out of Claude.
    void Listen()
    {
        var quietSince = DateTime.UtcNow;
        while (!closing)
        {
            Thread.Sleep(inCall ? 120 : 500);
            if (!inCall) { speaking = false; continue; }
            bool sound = Mic.Speaking();
            if (sound) quietSince = DateTime.UtcNow;
            bool now = sound || speaking && (DateTime.UtcNow - quietSince).TotalMilliseconds < 900; // ride over pauses between words
            if (now == speaking) continue;
            speaking = now;
            if (!closing) BeginInvoke((Action)delegate { if (inCall && controls && Array.IndexOf(CallTexts, message) >= 0) { message = CallText(); Render(); } });
        }
    }

    // Shows transparency changes as the slider moves, without touching a call.
    public void Preview()
    {
        if (wanted && !hideTimer.Enabled) Render();
        else Say("Transparency " + Config.Transparency + "%", Ink, false, 2500);
    }

    void Render() { Arrange(); using (var b = Draw()) Shapes.Show(Handle, b); }

    public void OpenSettings()
    {
        if (settings != null && !settings.Visible && settings.Outdated) { settings.Dispose(); settings = null; }
        if (settings == null) settings = new SettingsWindow(this);
        else if (!settings.Visible) settings.Reload();
        settings.Show();
        settings.WindowState = FormWindowState.Normal;
        settings.Activate();
    }

    // Goes to the latest session, or a new one when nothing is recent; or shows the list to choose from.
    public void RequestCall(bool list)
    {
        Work(delegate
        {
            // Claude holds the microphone for a few seconds after hanging up, so then go by its button.
            bool justEnded = (DateTime.UtcNow - endedAt).TotalSeconds < 10;
            if (justEnded ? ClaudeApp.Find(ClaudeApp.EndNames) != null : ClaudeApp.CallLive()) { Log.Write("shortcut: call already on"); ShowCall(); return; }
            var sessions = Sessions.Load();
            if (list) BeginInvoke((Action)delegate { Pick(sessions); });
            else StartCall(Sessions.LatestOrNew(sessions));
        });
    }

    void Pick(System.Collections.Generic.List<Session> sessions)
    {
        if (picker != null) return;
        hideTimer.Stop(); wanted = false; Hide();
        picker = new Picker(sessions, Native.GetForegroundWindow(), s => Work(delegate { StartCall(s); }));
        picker.FormClosed += delegate { picker = null; };
        picker.Show();
        Focus2.Give(picker.Handle);
        picker.Activate();
    }

    public void SuspendShortcut()
    {
        tap.Stop();
        Native.UnregisterHotKey(Handle, 1);
        Native.UnregisterHotKey(Handle, 3);
        MuteKey(false);
    }

    static bool Register(IntPtr h, int id, Keys k)
    {
        uint mods = 0x4000u | ((k & Keys.Alt) != 0 ? 1u : 0) | ((k & Keys.Control) != 0 ? 2u : 0) | ((k & Keys.Shift) != 0 ? 4u : 0);
        return Native.RegisterHotKey(h, id, mods, (uint)(k & Keys.KeyCode));
    }

    // The mute key is only taken from other programs while a call is on.
    bool MuteKey(bool on)
    {
        if (muteKeyOn) Native.UnregisterHotKey(Handle, 2);
        muteKeyOn = on && Config.On && Register(Handle, 2, Config.MuteCombo);
        return muteKeyOn || !on;
    }

    public bool MuteKeyFree()
    {
        bool ok = MuteKey(true);
        if (!inCall) MuteKey(false);
        return ok;
    }

    // Returns false when another program already owns the chosen key combination.
    public bool ApplyShortcut()
    {
        if (!live) return true;
        SuspendShortcut();
        if (inCall) MuteKey(true);
        tray.Text = "Ctrl\u00B2: " + (Config.On ? Config.Describe() + " to talk to Claude" : "shortcuts are off");
        if (!Config.On) return true;
        if (!Config.UseCombo) { tap.Start(); return true; }
        Register(Handle, 3, Config.ListCombo);
        return Register(Handle, 1, Config.Combo);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // clicked: never take the focus
        if (m.Msg == 0x312) { int id = (int)m.WParam; if (id == 2) ToggleMute(); else OnShortcut(id == 3); } // WM_HOTKEY
        base.WndProc(ref m);
    }

    void OnShortcut(bool list)
    {
        if (picker != null) picker.Accept(); // shortcut again to take the highlighted session
        else if (inCall && !list)
        {
            // A stray extra tap right after starting must not hang up.
            if ((DateTime.UtcNow - callSince).TotalSeconds < 3) Log.Write("shortcut: ignored, the call has only just started");
            else Work(EndCall);
        }
        else RequestCall(list);
    }

    void Work(Action job)
    {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try { lock (gate) job(); }
            catch (Exception e) { Say("Something went wrong", Color.IndianRed, false, 4000); Trace.WriteLine(e); }
            finally { Interlocked.Exchange(ref busy, 0); }
        });
    }

    void Say(string message, Color colour, bool controls, int hideAfter)
    {
        if (closing) return;
        BeginInvoke((Action)delegate
        {
            hideTimer.Stop();
            if (muteKeyOn != (controls && Config.On)) MuteKey(controls);
            this.message = message; dot = colour; this.controls = controls;
            if (!controls) hover = 0;
            wanted = true;
            if (Visible) Render();
            else if (claudeInFront < 2 || !(controls || message == "Call ended")) Appear();
            if (hideAfter > 0) { hideTimer.Interval = hideAfter; hideTimer.Start(); }
        });
    }

    void ShowCall()
    {
        if (!inCall) { callSince = DateTime.UtcNow; openMic = quietMuted = weMutedClaude = false; waitUntil = DateTime.MinValue; }
        inCall = true;
        if (PushToTalk) talkChanged.Set();
        int version = muteVersion;
        bool? now = ClaudeApp.IsMuted();
        if (!settling && version == muteVersion && now != null) muted = now.Value;
        FindSession();
        Say(CallText(), Ink, true, 0);
    }
    // Puts the microphone in the state the user asked for, and shows it.
    void TalkChanged()
    {
        talkChanged.Set();
        FollowMethod();
        if (inCall && controls) { message = CallText(); dot = Ink; Render(); }
    }

    // Push to talk with Claude's own button: keeps that button in step with the talk key.
    void FollowMethod()
    {
        if (!inCall || DateTime.UtcNow < waitUntil) return;
        bool asked = settling ? wantMuted : muted;
        if (PushToTalk && !Config.SilentMute) { if (asked != Waiting) { weMutedClaude = Waiting; AskClaude(Waiting); } }
        else if (weMutedClaude) { weMutedClaude = false; if (asked) AskClaude(false); } // the setting was changed during a call
    }
    void AskClaude(bool mute)
    {
        wantMuted = mute;
        settling = true;
        muteVersion++;
        muteChanged.Set();
        if (controls) { message = CallText(); dot = Ink; Render(); }
    }

    // Closes and opens the microphone. While it is closed, keeps checking whether Claude's dictation needs it.
    // That takes a moment to send anything, so this is early enough. Also catches a microphone plugged in since.
    void TalkWorker()
    {
        while (true)
        {
            talkChanged.WaitOne(MicClosed ? 150 : Timeout.Infinite);
            bool needed = MicClosed && Mic.Dictating();
            if (MicClosed) SafetyNet.Start();
            Mic.SetClosed(MicClosed && !needed);
            if (needed == dictating || closing) continue;
            dictating = needed;
            Log.Write(needed ? "microphone opened for dictation" : "dictation ended");
            BeginInvoke((Action)delegate { if (inCall && controls) { message = CallText(); Render(); } });
        }
    }

    string CallText()
    {
        if (dictating) return DictationText; // the call can hear this too
        if (settling) return wantMuted ? "Muting..." : "Unmuting...";
        if (muted && !(PushToTalk && !Config.SilentMute)) return MutedText; // muted with Claude's own button
        if (!PushToTalk && MicClosed) return MutedText;
        if (Waiting && !speaking) return adminInFront ? PressText : HoldText;
        return speaking && !holding ? "Claude is speaking" : "Listening to you";
    }

    void FindSession()
    {
        sessionAt = DateTime.UtcNow;
        var s = ClaudeApp.CallSession();
        if (s != null) current = s;
        sessionName = current == null ? "" : current.IsNew ? "New session" : current.Title;
    }

    // Runs on the pop-up's own thread, so it shows on the same key press.
    void ToggleMute()
    {
        if (!inCall) return;
        waitUntil = DateTime.MinValue;
        if (PushToTalk && !(Config.SilentMute && (muted || settling))) { openMic = !openMic; TalkChanged(); } // hands-free until pressed again
        else if (Config.SilentMute && !muted && !settling) { quietMuted = !quietMuted; TalkChanged(); }
        else AskClaude(!(settling ? wantMuted : muted)); // also undoes a mute that was set in Claude itself
    }

    void MuteWorker()
    {
        while (true)
        {
            muteChanged.WaitOne();
            int version;
            do
            {
                version = muteVersion;
                bool want = wantMuted;
                bool done = false;
                try { done = ClaudeApp.SetMuted(want, () => version != muteVersion) || version == muteVersion && ClaudeApp.SetMutedFresh(want); }
                catch (Exception e) { Trace.WriteLine(e); }
                if (version != muteVersion) continue;
                settling = false;
                if (done)
                {
                    muted = want;
                    BeginInvoke((Action)delegate { if (inCall && controls && version == muteVersion) { message = CallText(); Render(); } });
                    continue;
                }
                // Never claim to be muted when Claude doesn't confirm it.
                Log.Write((want ? "mute" : "unmute") + " not confirmed: " + ClaudeApp.Signals());
                muted = ClaudeApp.IsMuted() ?? false;
                waitUntil = DateTime.UtcNow.AddSeconds(8);
                BeginInvoke((Action)delegate { if (inCall && controls && version == muteVersion) { message = want ? "Mute failed, use Claude" : CallText(); dot = want ? Color.IndianRed : Ink; Render(); } });
            } while (version != muteVersion);
            if (version != muteVersion) muteChanged.Set();
        }
    }

    void StartCall(Session session)
    {
        bool wasOpen = ClaudeApp.Window() != IntPtr.Zero;
        FocusGuard.KeepMinimized = false;
        current = session;
        Log.Write("start: window open " + wasOpen + ", new session " + session.IsNew);
        Say(wasOpen ? "Connecting to Claude..." : "Opening Claude...", Color.Goldenrod, false, 0);
        if (!ClaudeApp.Open(session))
        {
            Log.Write("session did not open");
            Say("Couldn't open that session", Color.IndianRed, false, 4500);
            return;
        }
        // Opened from the tray just for this call: keep it off the screen, even when nothing else covers it.
        if (!wasOpen) FocusGuard.Minimize();
        // The app builds its accessibility tree on first request, so allow a few tries.
        bool pressed = false;
        for (int i = 0; i < (wasOpen ? 8 : 40) && !pressed; i++) { pressed = ClaudeApp.Press(ClaudeApp.Start, 10000); if (!pressed) Thread.Sleep(400); }
        if (!pressed)
        {
            Say(ClaudeApp.WindowFound ? "No voice button in the open Claude screen" : "Claude isn't open", Color.IndianRed, false, 4500);
            return;
        }
        for (int i = 0; i < 40; i++)
        {
            if (ClaudeApp.CallLive()) { Log.Write("connected: " + ClaudeApp.Signals()); ClaudeApp.Refresh(); backToTray = !wasOpen; ShowCall(); return; }
            Thread.Sleep(400);
        }
        Log.Write("pressed start, but no call seen: " + ClaudeApp.Signals());
        Say("The call didn't start", Color.IndianRed, false, 4500);
    }

    void EndCall()
    {
        ClaudeApp.Refresh();
        bool pressed = ClaudeApp.Press(ClaudeApp.EndNames);
        if (!pressed && ClaudeApp.CallLive())
        {
            Log.Write("end: no button here, trying a fresh copy");
            Say("Hanging up...", Color.Goldenrod, true, 0);
            pressed = ClaudeApp.PressEndFresh();
        }
        if (!pressed && ClaudeApp.CallLive())
        {
            Log.Write("end: still no button, reopening Claude");
            ClaudeApp.Reopen(current);
            for (int i = 0; i < 12 && !pressed; i++) { Thread.Sleep(300); pressed = ClaudeApp.Press(ClaudeApp.EndNames) || ClaudeApp.PressEndFresh(); }
        }
        for (int i = 0; i < 25; i++)
        {
            // Either the microphone is free, or the button we pressed is gone.
            if (!ClaudeApp.CallLive() || pressed && i > 0 && ClaudeApp.Find(ClaudeApp.EndNames) == null) { CallEnded(); return; }
            Thread.Sleep(300);
        }
        Log.Write("end: still on, pressed " + pressed);
        ShowCall(); // still connected, so keep the controls up
        if (!pressed) Say("Open Claude to hang up", Color.IndianRed, true, 0);
    }

    void CallEnded()
    {
        Log.Write("call ended");
        endedAt = DateTime.UtcNow;
        inCall = false;
        muted = false;
        openMic = quietMuted = weMutedClaude = settling = false;
        talkChanged.Set();
        Mic.SetClosed(false);
        current = null;
        Say("Call ended", Color.Gray, false, 1500);
        if (backToTray) { backToTray = false; for (int i = 0; i < 20 && ClaudeApp.CallLive(); i++) Thread.Sleep(500); if (!ClaudeApp.CallLive()) { ClaudeApp.CloseToTray(); Thread.Sleep(2000); } }
        FocusGuard.KeepMinimized = false;
    }

    // Closes the pop-up when the call ends from the Claude side.
    void Watch()
    {
        int misses = 0;
        while (!closing)
        {
            Thread.Sleep(700);
            if (!inCall) { misses = 0; continue; }
            if (backToTray && ClaudeApp.Owns(Native.GetForegroundWindow())) backToTray = false; // the user is using Claude: leave it open
            try
            {
                lock (gate)
                {
                    if (!inCall) continue;
                    misses = ClaudeApp.CallLive() ? 0 : misses + 1;
                    if (misses >= 6) { Log.Write("call gone: " + ClaudeApp.Signals()); CallEnded(); }
                    else if (misses == 0)
                    {
                        int version = muteVersion;
                        bool? now = ClaudeApp.IsMuted();
                        if (!settling && version == muteVersion && now != null && now != muted) ShowCall(); // muted or unmuted in Claude
                        if ((DateTime.UtcNow - sessionAt).TotalSeconds > 6) // the session may have been renamed
                        {
                            string before = sessionName;
                            FindSession();
                            if (sessionName != before) BeginInvoke((Action)delegate { if (wanted && controls) Render(); });
                        }
                    }
                }
            }
            catch (Exception e) { Trace.WriteLine(e); }
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        if (Array.IndexOf(args, "--press-end") >= 0)
        {
            bool done = false;
            ClaudeApp.Refresh();
            for (int i = 0; i < 5 && !done; i++) { done = ClaudeApp.Press(ClaudeApp.EndNames); if (!done) Thread.Sleep(300); }
            Thread.Sleep(done ? 1500 : 0); // long enough to hand focus back if Claude takes it
            Environment.Exit(done ? 0 : 1);
        }
        if (args.Length == 2 && args[0] == "--safety-net") { SafetyNet.Wait(int.Parse(args[1])); return; }
        foreach (bool want in new[] { true, false })
            if (Array.IndexOf(args, want ? "--mute" : "--unmute") >= 0)
            {
                bool done = ClaudeApp.SetMuted(want);
                Thread.Sleep(done ? 800 : 0);
                Environment.Exit(done ? 0 : 1);
            }
        bool first;
        using (new Mutex(true, "CtrlSquared", out first))
        {
            var show = new EventWaitHandle(false, EventResetMode.AutoReset, "CtrlSquared.Show");
            bool quiet = Array.IndexOf(args, "--background") >= 0;
            if (!first) { if (!quiet) show.Set(); return; } // opening it again brings up the settings
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            SafetyNet.CatchErrors();
            OldName.MoveOver();
            Config.Load();
            Log.Write("version " + AppVersion.Text + " started");
            var p = new Popup(true);
            ThreadPool.RegisterWaitForSingleObject(show, delegate { p.BeginInvoke((Action)p.OpenSettings); }, null, -1, false);
            try { if (Autostart.Available && (Autostart.Enabled || StartMenu.Enabled)) Autostart.CopyToPrograms(); }
            catch (Exception e) { Trace.WriteLine(e); }
            if (!quiet) p.OpenSettings();
            Application.Run(new ApplicationContext());
            GC.KeepAlive(p);
        }
    }
}
