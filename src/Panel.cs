// The control panel window.
using System;
using System.Drawing;
using System.Windows.Forms;

class SettingsWindow : Form
{
    const int Wide = 480, Side = 24, RowTall = 36;
    readonly Popup owner;
    readonly Label status = new Label();
    readonly Choice kind = new Choice(new[] { "Double-tap a key", "Press keys together" }, 0);
    readonly Choice tapKey = new Choice(Config.TapNames, 2), talkKey = new Choice(Config.TapNames, 1);
    readonly KeysBox combo = new KeysBox(false), list = new KeysBox(true), mute = new KeysBox(false);
    readonly Choice method = new Choice(new[] { "Ctrl\u00B2, silently", "Claude's own button" }, 0);
    readonly Slider speed = new Slider(200, 700, 100, v => (v / 1000.0).ToString("0.0") + " s");
    readonly Choice fresh = new Choice(new[] { "After a day unused", "After a week unused", "Only if there are none" }, 0);
    readonly Choice position = new Choice(new[] { "Bottom of the screen", "Top of the screen", "Where I drag it" }, 0);
    readonly Slider clear = new Slider(0, 80, 5, v => v + "%");
    readonly Switch on = new Switch(), startup = new Switch(), menu = new Switch(), talk = new Switch();
    readonly Label startNote = new Label();
    readonly System.Collections.Generic.List<int> lines = new System.Collections.Generic.List<int>();
    readonly bool dark;
    bool loading = true;
    int y;

    // Windows has switched between light and dark since this window was made.
    public bool Outdated { get { return dark != Theme.WindowsIsDark(); } }

    public SettingsWindow(Popup popup)
    {
        owner = popup;
        dark = Theme.WindowsIsDark();
        Theme.Load(dark);
        Text = "Ctrl\u00B2";
        Icon = Ui.Icon(32);
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        Font = Theme.Text;
        BackColor = Theme.Back;
        ForeColor = Theme.Ink;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var picture = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom };
        using (var i = Ui.Icon(64)) picture.Image = i.ToBitmap();
        Put(picture, Side, 20, 44, 44);
        Put(new Label { Text = "Ctrl\u00B2", Font = Theme.Title, UseMnemonic = false }, Side + 56, 17, 200, 26);
        status.Font = Theme.Small; status.ForeColor = Theme.Soft;
        Put(status, Side + 57, 43, 370, 22);
        Put(new Label { Text = AppVersion.Text, Font = Theme.Tiny, ForeColor = Theme.Soft, TextAlign = ContentAlignment.TopRight }, Wide - Side - 80, 22, 80, 18);

        y = 80;
        Heading("Shortcuts");
        Row("Shortcuts on", on, 60);
        Row("How to start a call", kind, 200);
        Row("Start or end a call", tapKey, 260);
        PutBeside(combo, 260);
        Row("Choose a session", list, 270);
        Row("Mute and unmute", mute, 260);
        Row("Mute with", method, 220);
        Row("Time between taps", speed, 200);
        Row("Push to talk", talk, 60);
        Row("Hold to talk", talkKey, 200);
        Heading("Calls");
        Row("Start a new session", fresh, 220);
        Row("Call bar position", position, 220);
        Row("Call bar transparency", clear, 200);
        Heading("System");
        Row("Start with Windows", startup, 60);
        startNote.Font = Theme.Tiny; startNote.ForeColor = Theme.Soft; startNote.TextAlign = ContentAlignment.MiddleRight;
        Put(startNote, 180, y - RowTall + 10, Wide - Side - 180 - 46, 22);

        Row("Show in Start menu", menu, 60);

        y += 14;
        var call = new QuietButton("Start a call", true, false);
        call.Click += delegate { owner.RequestCall(false); };
        Put(call, Side, y, 108, 34);
        var quit = new QuietButton("Quit", false, true);
        quit.Click += delegate { Application.Exit(); };
        Put(quit, Wide - Side - 64 - 72, y, 64, 34);
        var close = new QuietButton("Close", false, false);
        close.Click += delegate { Hide(); };
        Put(close, Wide - Side - 64, y, 64, 34);
        y += 34 + 20;

        int room = Screen.FromPoint(Cursor.Position).WorkingArea.Height - Ui.S(60);
        ClientSize = new Size(Ui.S(Wide), Math.Min(Ui.S(y), room));
        if (Ui.S(y) > room) { AutoScroll = true; Width += SystemInformation.VerticalScrollBarWidth; } // small screens

        Reload();
        kind.SelectedIndexChanged += delegate { Apply(); };
        tapKey.SelectedIndexChanged += delegate { Apply(); };
        speed.ValueChanged += delegate { Apply(); };
        talk.CheckedChanged += delegate { Apply(); };
        method.SelectedIndexChanged += delegate { Apply(); };
        talkKey.SelectedIndexChanged += delegate { Apply(); };
        fresh.SelectedIndexChanged += delegate { Apply(); };
        position.SelectedIndexChanged += delegate { Apply(); };
        on.CheckedChanged += delegate { Apply(); };
        startup.CheckedChanged += delegate { Try(startup, () => Autostart.Enabled = startup.Checked); };
        menu.CheckedChanged += delegate { Try(menu, () => StartMenu.Enabled = menu.Checked); };
        clear.ValueChanged += delegate
        {
            if (loading) return;
            Config.Transparency = clear.Value;
            Config.Save();
            owner.Preview();
        };
        LetPick(combo, () => Config.Combo, k => k != Config.MuteCombo, k => Config.Combo = k);
        LetPick(mute, () => Config.MuteCombo, k =>
        {
            if (k == Config.Combo) return false;
            Keys old = Config.MuteCombo;
            Config.MuteCombo = k;
            bool free = owner.MuteKeyFree();
            Config.MuteCombo = old;
            return free;
        }, k => Config.MuteCombo = k);
    }

    // While a key box has the focus, the shortcuts are off so the keys can be pressed freely.
    void LetPick(KeysBox box, Func<Keys> current, Func<Keys, bool> allowed, Action<Keys> save)
    {
        box.Enter += delegate { owner.SuspendShortcut(); box.Note = "Press the keys"; };
        box.Leave += delegate { box.Combination = Config.ComboName(current()); ShowState(owner.ApplyShortcut()); };
        box.Picked += k =>
        {
            if (!allowed(k)) { box.Note = "Already in use"; return; }
            save(k);
            Config.Save();
            ActiveControl = null; // done: leaving the box turns the shortcuts back on
        };
    }

    void Put(Control c, int x, int top, int w, int h) { c.SetBounds(Ui.S(x), Ui.S(top), Ui.S(w), Ui.S(h)); Controls.Add(c); }
    void Heading(string t)
    {
        y += 12;
        Put(new Label { Text = t, Font = Theme.Small, ForeColor = Theme.Soft, TextAlign = ContentAlignment.BottomLeft }, Side - 3, y, 300, 22);
        y += 24;
    }
    void Row(string name, Control c, int w)
    {
        c.AccessibleName = name;
        var label = new Label { Text = name, TextAlign = ContentAlignment.MiddleLeft };
        c.EnabledChanged += delegate { label.ForeColor = c.Enabled ? Theme.Ink : Theme.Off; };
        Put(label, Side - 3, y + 1, Wide - Side * 2 - w, RowTall - 2);
        Put(c, Wide - Side - w, y + 1, w, RowTall - 2);
        y += RowTall;
        lines.Add(y);
    }
    void PutBeside(Control c, int w) { c.AccessibleName = "Start or end a call"; Put(c, Wide - Side - w, y - RowTall + 1, w, RowTall - 2); }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using (var p = new Pen(Theme.Line))
            foreach (int line in lines) e.Graphics.DrawLine(p, Ui.S(Side), Ui.S(line) + AutoScrollPosition.Y, Ui.S(Wide - Side), Ui.S(line) + AutoScrollPosition.Y);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.TitleBar(Handle); }
    protected override void OnShown(EventArgs e) { base.OnShown(e); ActiveControl = null; }

    public void Reload()
    {
        loading = true;
        kind.SelectedIndex = Config.UseCombo ? 1 : 0;
        tapKey.SelectedIndex = Array.IndexOf(Config.TapKeys, Config.TapKey);
        combo.Combination = Config.ComboName(Config.Combo);
        mute.Combination = Config.ComboName(Config.MuteCombo);
        speed.Value = Config.TapGap;
        talk.Checked = Config.PushToTalk;
        method.SelectedIndex = Config.SilentMute ? 0 : 1;
        talkKey.SelectedIndex = Array.IndexOf(Config.TapKeys, Config.TalkKey);
        fresh.SelectedIndex = Config.FreshDays == 0 ? 2 : Config.FreshDays >= 7 ? 1 : 0;
        position.SelectedIndex = Config.BarMoved ? 2 : Config.PopupAtTop ? 1 : 0;
        clear.Value = Config.Transparency;
        on.Checked = Config.On;
        startup.Enabled = Autostart.Available;
        startup.Checked = Autostart.Available && Autostart.Enabled;
        menu.Enabled = Autostart.Available;
        menu.Checked = Autostart.Available && StartMenu.Enabled;
        startNote.Text = Autostart.Available ? "" : "Open Ctrl\u00B2 from File Explorer";
        loading = false;
        ShowState(owner.ApplyShortcut());
    }

    void Apply()
    {
        if (loading) return;
        Config.UseCombo = kind.SelectedIndex == 1;
        Config.TapKey = Config.TapKeys[tapKey.SelectedIndex];
        Config.TapGap = speed.Value;
        Config.PushToTalk = talk.Checked;
        Config.SilentMute = method.SelectedIndex == 0;
        Config.TalkKey = Config.TapKeys[talkKey.SelectedIndex];
        Config.BarMoved = position.SelectedIndex == 2;
        if (!Config.BarMoved) Config.PopupAtTop = position.SelectedIndex == 1;
        Config.FreshDays = new[] { 1, 7, 0 }[fresh.SelectedIndex];
        Config.On = on.Checked;
        Config.Save();
        ShowState(owner.ApplyShortcut());
        owner.MoveBar();
    }

    void ShowState(bool ok)
    {
        tapKey.Visible = !Config.UseCombo;
        combo.Visible = Config.UseCombo;
        // A setting can only be changed while the switch it belongs to is on.
        kind.Enabled = tapKey.Enabled = combo.Enabled = list.Enabled = mute.Enabled = method.Enabled = talk.Enabled = Config.On;
        speed.Enabled = Config.On && !Config.UseCombo;
        talkKey.Enabled = Config.On && Config.PushToTalk;
        list.Combination = Config.UseCombo ? Config.ComboName(Config.ListCombo) : Config.ListKey + " + " + Config.TapName + " + " + Config.TapName;
        status.ForeColor = ok ? Theme.Soft : Theme.Danger;
        status.Text = !ok ? "Another program uses those keys. Pick others."
            : !Config.On ? "The shortcuts are off."
            : !Config.UseCombo && Config.TapKey == 0xA3 ? "Right Ctrl may also start Claude's dictation."
            : "Talk to Claude from any app";
    }

    // Changes something in Windows, and puts the switch back if that fails.
    void Try(Switch box, Action change)
    {
        if (loading) return;
        try { change(); ShowState(true); }
        catch (Exception e)
        {
            loading = true; box.Checked = !box.Checked; loading = false;
            status.ForeColor = Theme.Danger;
            status.Text = "Windows didn't allow that change.";
            Log.Write(box.AccessibleName + ": " + e.GetType().Name);
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; ActiveControl = null; Hide(); }
        base.OnFormClosing(e);
    }
}
