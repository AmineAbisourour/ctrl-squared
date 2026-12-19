// Checks for working on Ctrl2. Never presses keys or buttons, so it is safe during a call. Run through check.ps1.
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class Check
{
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);

    [STAThread]
    static void Main(string[] args)
    {
        Native.SetProcessDPIAware();
        if (args.Length == 2 && args[0] == "pictures") Pictures(args[1]); else State();
        Environment.Exit(0);
    }

    // What the helper can see right now.
    static void State()
    {
        IntPtr window;
        string page = ClaudeApp.Page(out window);
        Console.WriteLine("call on:            " + ClaudeApp.CallLive() + " (" + ClaudeApp.Signals() + ")");
        Console.WriteLine("Claude's own mute:  " + (ClaudeApp.IsMuted() == null ? "unknown" : ClaudeApp.IsMuted().ToString()));
        Console.WriteLine("silent mute:        " + Mic.Describe());
        Console.WriteLine("Claude is speaking: " + Mic.Speaking() + ", taking dictation: " + Mic.Dictating());
        Console.WriteLine("Claude's window:    " + (window == IntPtr.Zero ? "closed or in the tray" : Native.IsIconic(window) ? "minimized" : "open")
            + ", in front: " + ClaudeApp.Owns(Native.GetForegroundWindow()) + ", showing: " + (page.Contains("/local_") ? "a session" : page == "" ? "unknown" : "another page"));
        Console.WriteLine("administrator window in front: " + AdminWindow.InFront());
    }

    const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    static void Set(object o, string field, object value) { o.GetType().GetField(field, Any).SetValue(o, value); }

    // Draws the control panel in light and dark, and the call bar in its states, without showing anything.
    static void Pictures(string folder)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var bar = new Popup(false);
        foreach (bool dark in new[] { true, false })
        {
            Theme.Forced = dark;
            var panel = new SettingsWindow(bar) { StartPosition = FormStartPosition.Manual, Location = new Point(-4000, 0), ShowInTaskbar = false };
            panel.Show();
            Application.DoEvents();
            using (var b = new Bitmap(panel.Width, panel.Height))
            {
                using (var g = Graphics.FromImage(b)) { var dc = g.GetHdc(); PrintWindow(panel.Handle, dc, 2); g.ReleaseHdc(dc); }
                b.Save(Path.Combine(folder, "panel-" + (dark ? "dark" : "light") + ".png"));
            }
            panel.Dispose();
        }
        Config.PushToTalk = true; Config.SilentMute = true;
        Set(bar, "inCall", true); Set(bar, "controls", true); Set(bar, "muteKeyOn", true); Set(bar, "sessionName", "My session");
        using (var sheet = new Bitmap(Ui.S(560), Ui.S(440)))
        {
            using (var g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(200, 205, 215));
                int y = Ui.S(10);
                // waiting, holding, Claude speaking, muted in Claude, administrator window, pointing at its i
                for (int i = 0; i < 6; i++)
                {
                    Config.PushToTalk = i != 3;
                    Set(bar, "holding", i == 1); Set(bar, "speaking", i == 2); Set(bar, "muted", i == 3); Set(bar, "adminInFront", i > 3); Set(bar, "hover", i == 5 ? 4 : 0);
                    Set(bar, "message", typeof(Popup).GetMethod("CallText", Any).Invoke(bar, null));
                    typeof(Popup).GetMethod("Arrange", Any).Invoke(bar, null);
                    using (var b = bar.Draw()) g.DrawImage(b, Ui.S(16), y, b.Width, b.Height);
                    y += Ui.S(50);
                }
                using (var n = Note.Draw(bar.AdminText)) g.DrawImage(n, Ui.S(16), y, n.Width, n.Height);
            }
            sheet.Save(Path.Combine(folder, "bar.png"));
        }
        Console.WriteLine("drew panel-dark.png, panel-light.png and bar.png in " + folder);
    }
}
