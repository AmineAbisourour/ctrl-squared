// Saved settings, start-with-Windows, and the Start menu entry.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Ui
{
    static readonly float scale = ReadScale();
    static float ReadScale() { using (var g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
    public static int S(int px) { return (int)Math.Round(px * scale); }
    public static Icon Icon(int size)
    {
        using (var s = typeof(Ui).Assembly.GetManifestResourceStream("app.ico")) return new Icon(s, size, size);
    }
}

static class Config
{
    const string KeyPath = @"Software\CtrlSquared";
    public static readonly int[] TapKeys = { 0xA2, 0xA3, 0xA0, 0xA1, 0xA4, 0xA5 };
    public static readonly string[] TapNames = { "Left Ctrl", "Right Ctrl", "Left Shift", "Right Shift", "Left Alt", "Right Alt" };

    public static bool On = true, UseCombo = false, PopupAtTop = false, BarMoved = false, PushToTalk = false, SilentMute = true;
    public static int TapKey = 0xA2, TapGap = 400, TalkKey = 0xA2, Transparency = 15, BarX = 500, BarY = 900, FreshDays = 1; // FreshDays 0: only start a new session when there are none
    public static Keys Combo = Keys.Control | Keys.Shift | Keys.Space, MuteCombo = Keys.Control | Keys.M;

    public static void Load()
    {
        using (var k = Registry.CurrentUser.OpenSubKey(KeyPath))
        {
            if (k == null) return;
            On = Read(k, "On", 1) != 0;
            UseCombo = Read(k, "UseCombo", 0) != 0;
            PopupAtTop = Read(k, "PopupAtTop", 0) != 0;
            BarMoved = Read(k, "BarMoved", 0) != 0;
            BarX = Read(k, "BarX", BarX);
            BarY = Read(k, "BarY", BarY);
            FreshDays = Math.Max(0, Read(k, "FreshDays", FreshDays));
            MuteCombo = (Keys)Read(k, "MuteCombo", (int)MuteCombo);
            Transparency = Math.Max(0, Math.Min(80, Read(k, "Transparency", Transparency)));
            TapGap = Math.Max(200, Math.Min(700, Read(k, "TapGap", TapGap)));
            int key = Read(k, "TapKey", TapKey);
            if (Array.IndexOf(TapKeys, key) >= 0) TapKey = key;
            PushToTalk = Read(k, "PushToTalk", 0) != 0;
            SilentMute = Read(k, "SilentMute", 1) != 0;
            key = Read(k, "TalkKey", TalkKey);
            if (Array.IndexOf(TapKeys, key) >= 0) TalkKey = key;
            Combo = (Keys)Read(k, "Combo", (int)Combo);
        }
    }
    static int Read(RegistryKey k, string name, int fallback)
    {
        object v = k.GetValue(name);
        return v is int ? (int)v : fallback;
    }
    public static void Save()
    {
        using (var k = Registry.CurrentUser.CreateSubKey(KeyPath))
        {
            k.SetValue("On", On ? 1 : 0); k.SetValue("UseCombo", UseCombo ? 1 : 0); k.SetValue("PopupAtTop", PopupAtTop ? 1 : 0);
            k.SetValue("FreshDays", FreshDays); k.SetValue("MuteCombo", (int)MuteCombo);
            k.SetValue("PushToTalk", PushToTalk ? 1 : 0); k.SetValue("TalkKey", TalkKey); k.SetValue("SilentMute", SilentMute ? 1 : 0);
            k.SetValue("BarMoved", BarMoved ? 1 : 0); k.SetValue("BarX", BarX); k.SetValue("BarY", BarY);
            k.SetValue("Transparency", Transparency); k.SetValue("TapGap", TapGap); k.SetValue("TapKey", TapKey); k.SetValue("Combo", (int)Combo);
        }
    }
    // Where the middle of the call bar sits, in thousandths of the screen, so it fits every screen.
    public static bool BarNearTop { get { return BarMoved ? BarY < 500 : PopupAtTop; } }
    public static string TalkName { get { return TapNames[Array.IndexOf(TapKeys, TalkKey)]; } }
    public static string TapName { get { return TapNames[Array.IndexOf(TapKeys, TapKey)]; } }
    public static string ComboName(Keys k)
    {
        string s = "";
        if ((k & Keys.Control) != 0) s += "Ctrl + ";
        if ((k & Keys.Alt) != 0) s += "Alt + ";
        if ((k & Keys.Shift) != 0) s += "Shift + ";
        Keys key = k & Keys.KeyCode;
        return s + (key >= Keys.D0 && key <= Keys.D9 ? ((char)key).ToString() : key.ToString());
    }
    // The shortcut that opens the session list: the same one plus Shift (or Alt, or Ctrl, if Shift is taken).
    public static Keys ListCombo { get { return (Combo & Keys.Shift) == 0 ? Combo | Keys.Shift : (Combo & Keys.Alt) == 0 ? Combo | Keys.Alt : Combo | Keys.Control; } }
    public static string ListKey
    {
        get
        {
            if (!UseCombo) return TapKey == 0xA0 || TapKey == 0xA1 ? "Ctrl" : "Shift";
            return (Combo & Keys.Shift) == 0 ? "Shift" : (Combo & Keys.Alt) == 0 ? "Alt" : "Ctrl";
        }
    }
    public static string Describe() { return UseCombo ? "Press " + ComboName(Combo) : "Double-tap " + TapName; }
}

static class Autostart
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run"; // Task Manager's on/off switch
    const string Name = "CtrlSquared";
    public static readonly string Installed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\CtrlSquared\CtrlSquared.exe");

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetCurrentPackageFullName(ref int len, IntPtr name);
    // Started from inside a packaged app, Windows would keep our registry changes private to that app.
    public static bool Available { get { int n = 0; return GetCurrentPackageFullName(ref n, IntPtr.Zero) == 15700; } }

    public static bool Enabled
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Run)) if (k == null || k.GetValue(Name) == null) return false;
            using (var k = Registry.CurrentUser.OpenSubKey(Approved))
            {
                var state = k == null ? null : k.GetValue(Name) as byte[];
                return state == null || state.Length == 0 || (state[0] & 1) == 0;
            }
        }
        set
        {
            using (var k = Registry.CurrentUser.CreateSubKey(Run))
            {
                if (!value) { k.DeleteValue(Name, false); return; }
                CopyToPrograms();
                k.SetValue(Name, "\"" + Installed + "\" --background");
            }
            using (var k = Registry.CurrentUser.OpenSubKey(Approved, true)) if (k != null) k.DeleteValue(Name, false);
        }
    }
    // Windows starts a permanent copy, so it keeps working if the original folder goes away.
    public static void CopyToPrograms()
    {
        if (string.Equals(Application.ExecutablePath, Installed, StringComparison.OrdinalIgnoreCase)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(Installed));
        File.Copy(Application.ExecutablePath, Installed, true);
    }
}

// The Ctrl2 entry in the Start menu. It opens the same permanent copy that starts with Windows.
static class StartMenu
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLink
    {
        void GetPath(IntPtr s, int n, IntPtr d, int f); void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
        void GetDescription(IntPtr s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory(IntPtr s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetArguments(IntPtr s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
        void GetIconLocation(IntPtr s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, int r); void Resolve(IntPtr h, int f);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    [DllImport("shell32.dll")] static extern void SHChangeNotify(int what, int flags, IntPtr a, IntPtr b);

    static readonly string Entry = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Ctrl\u00B2.lnk");

    public static bool Enabled
    {
        get { return File.Exists(Entry); }
        set
        {
            if (!value) File.Delete(Entry);
            else
            {
                Autostart.CopyToPrograms();
                string folder = Path.GetDirectoryName(Autostart.Installed), icon = Path.Combine(folder, "CtrlSquared.ico");
                // Windows remembers icons by file name, so a separate icon file makes it load the current one.
                using (var from = typeof(StartMenu).Assembly.GetManifestResourceStream("app.ico")) using (var to = File.Create(icon)) from.CopyTo(to);
                var link = (IShellLink)new ShellLink();
                link.SetPath(Autostart.Installed);
                link.SetWorkingDirectory(folder);
                link.SetIconLocation(icon, 0);
                link.SetDescription("Talk to Claude from any app");
                ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Save(Entry, true);
                Marshal.ReleaseComObject(link);
            }
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero); // refresh icons
        }
    }
}

// Before version 1.2.0 the files, settings and process were called DoubleCtrlVoice. Moves everything over, once.
static class OldName
{
    const string Old = "DoubleCtrlVoice", Run = @"Software\Microsoft\Windows\CurrentVersion\Run",
        Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public static void MoveOver()
    {
        if (!Autostart.Available) return;
        try
        {
            foreach (var p in System.Diagnostics.Process.GetProcessesByName(Old)) using (p) { p.Kill(); p.WaitForExit(3000); }
            using (var from = Registry.CurrentUser.OpenSubKey(@"Software\" + Old))
            {
                if (from != null)
                    using (var to = Registry.CurrentUser.CreateSubKey(@"Software\CtrlSquared"))
                        foreach (string n in from.GetValueNames()) if (to.GetValue(n) == null) to.SetValue(n, from.GetValue(n));
            }
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\" + Old, false);

            bool started = false;
            using (var k = Registry.CurrentUser.OpenSubKey(Run, true))
                if (k != null && k.GetValue(Old) != null) { started = true; k.DeleteValue(Old); }
            using (var k = Registry.CurrentUser.OpenSubKey(Approved, true))
            {
                var state = k == null ? null : k.GetValue(Old) as byte[];
                if (state != null) { if ((state[0] & 1) != 0) started = false; k.DeleteValue(Old); } // switched off in Task Manager
            }
            if (started) Autostart.Enabled = true;

            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\" + Old);
            if (!Directory.Exists(folder)) return;
            if (StartMenu.Enabled) StartMenu.Enabled = true; // point the entry at the new file
            foreach (string n in new[] { Old + ".exe", "ctrl2.ico", "log.txt" }) File.Delete(Path.Combine(folder, n));
            if (Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
            Log.Write("moved over from the old name");
        }
        catch (Exception e) { Log.Write("moving from the old name: " + e.GetType().Name); }
    }
}