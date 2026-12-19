// The look of Ctrl2: colors that follow the Windows light or dark setting, and the controls used in the panel.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

static class Theme
{
    public static bool Dark;
    public static Color Back, Ink, Soft, Line, Fill, Hover, Main, MainHover, OnMain, Accent, Off, Danger, Menu;
    public static readonly Font Text = new Font("Segoe UI", 10.5f), Small = new Font("Segoe UI", 9.75f), Tiny = new Font("Segoe UI", 9f),
        Title = new Font("Segoe UI Semibold", 13.5f);

    public static bool? Forced = null; // for drawing pictures, see tools/Check.cs
    public static bool WindowsIsDark()
    {
        if (Forced != null) return Forced.Value;
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
        {
            object v = k == null ? null : k.GetValue("AppsUseLightTheme");
            return v is int && (int)v == 0;
        }
    }
    public static void Load(bool dark)
    {
        Dark = dark;
        Back = Pick(0xFFFFFF, 0x1F1F1F); Ink = Pick(0x191919, 0xEDEDED); Soft = Pick(0x666666, 0xA3A3A3);
        Line = Pick(0xEBEBEB, 0x2E2E2E); Fill = Pick(0xF2F2F2, 0x353535); Hover = Pick(0xE8E8E8, 0x424242);
        Main = Pick(0x191919, 0xEFEFEF); MainHover = Pick(0x3C3C3C, 0xD7D7D7); OnMain = Pick(0xFFFFFF, 0x191919);
        Accent = Pick(0x2C6FDB, 0x3F7FE0); Off = Pick(0xC4C4C4, 0x5A5A5A); Danger = Pick(0xB3261E, 0xF2938C); Menu = Pick(0xFFFFFF, 0x303030);
    }
    static Color Pick(int light, int dark) { return Color.FromArgb(unchecked((int)0xFF000000) | (Dark ? dark : light)); }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int what, ref int value, int size);
    public static void TitleBar(IntPtr window) { int on = Dark ? 1 : 0; DwmSetWindowAttribute(window, 20, ref on, 4); }

    public static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
    public static void Chevron(Graphics g, float x, float y, Color c)
    {
        float u = Ui.S(16) / 16f;
        using (var pen = new Pen(c, 1.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            g.DrawLines(pen, new[] { new PointF(x - 4 * u, y - 2 * u), new PointF(x, y + 2 * u), new PointF(x + 4 * u, y - 2 * u) });
    }

    // Draws keys such as [Ctrl] [M], ending at the given right edge. Returns the width used.
    public static int Keys(Graphics g, IList<string> names, int right, int middle, Color face, Color ink)
    {
        int h = Ui.S(26), x = right;
        for (int i = names.Count - 1; i >= 0; i--)
        {
            int w = TextRenderer.MeasureText(g, names[i], Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(18);
            var r = new Rectangle(x - w, middle - h / 2, w, h);
            Shapes.Panel(g, r, Ui.S(6), face, Color.Empty, 0);
            TextRenderer.DrawText(g, names[i], Small, r, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x -= w + Ui.S(4);
        }
        return right - x - Ui.S(4);
    }

    class Renderer : ToolStripProfessionalRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Menu); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Dark ? Hover : Line)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected) return;
            Prepare(e.Graphics);
            Shapes.Panel(e.Graphics, new RectangleF(Ui.S(4), 1, e.Item.Width - Ui.S(8), e.Item.Height - 2), Ui.S(6), Dark ? Hover : Fill, Color.Empty, 0);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Ink; base.OnRenderItemText(e); }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var p = new Pen(Dark ? Hover : Line)) e.Graphics.DrawLine(p, Ui.S(8), e.Item.Height / 2, e.Item.Width - Ui.S(8), e.Item.Height / 2);
        }
    }
    public static void Style(ContextMenuStrip m) { m.Renderer = new Renderer(); m.Font = Small; m.ShowImageMargin = false; m.Padding = new Padding(0, Ui.S(4), 0, Ui.S(4)); }
}

// Shared behavior: smooth painting, hover, keyboard focus.
abstract class Drawn : Control
{
    bool over;
    protected bool Over { get { return over && Enabled; } set { over = value; } }
    protected Color Ink { get { return Enabled ? Theme.Ink : Theme.Off; } }
    protected Color Soft { get { return Enabled ? Theme.Soft : Theme.Off; } }
    protected Drawn()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false); // a quick second click counts as a click
        TabStop = true;
        BackColor = Theme.Back;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Over = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Over = false; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (CanSelect) Focus(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    protected void Ring(Graphics g, RectangleF r, float curve)
    {
        if (Focused && ShowFocusCues) Shapes.Panel(g, r, curve, Color.Transparent, Theme.Accent, Ui.S(2));
    }
    protected override void OnPaint(PaintEventArgs e) { e.Graphics.Clear(Theme.Back); Theme.Prepare(e.Graphics); Draw(e.Graphics); }
    protected abstract void Draw(Graphics g);
}

class Switch : Drawn
{
    bool on;
    public event EventHandler CheckedChanged;
    public Switch() { AccessibleRole = AccessibleRole.CheckButton; Cursor = Cursors.Hand; }
    public bool Checked
    {
        get { return on; }
        set { if (on == value) return; on = value; Invalidate(); AccessibleDescription = on ? "On" : "Off"; if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); Checked = !Checked; }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Checked = !Checked; }
    protected override void Draw(Graphics g)
    {
        int h = Ui.S(20), w = Ui.S(36), gap = Ui.S(2);
        var r = new Rectangle(Width - w - gap, (Height - h) / 2, w, h);
        Shapes.Pill(g, r, !Enabled ? Theme.Line : on ? Theme.Accent : Theme.Off);
        int d = h - gap * 2;
        Shapes.Pill(g, new Rectangle(on ? r.Right - gap - d : r.X + gap, r.Y + gap, d, d), Enabled ? Color.White : Theme.Off);
        Ring(g, new RectangleF(r.X - gap, r.Y - gap, w + gap * 2, h + gap * 2), (h + gap * 2) / 2f);
    }
}

// A quiet button that shows the current choice and opens a menu. Can show the choice as a key, once or twice.
class Choice : Drawn
{
    readonly string[] items;
    readonly int asKeys;
    int index;
    public event EventHandler SelectedIndexChanged;
    public Choice(string[] options, int keys) { items = options; asKeys = keys; AccessibleRole = AccessibleRole.ComboBox; Cursor = Cursors.Hand; }
    public int SelectedIndex
    {
        get { return index; }
        set { value = Math.Max(0, Math.Min(items.Length - 1, value)); AccessibleDescription = items[value]; if (index == value) return; index = value; Invalidate(); if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty); }
    }
    int Wide() { using (var g = CreateGraphics()) return TextRenderer.MeasureText(g, items[index], Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(40); }
    void Open()
    {
        var menu = new ContextMenuStrip();
        Theme.Style(menu);
        for (int i = 0; i < items.Length; i++)
        {
            int pick = i;
            var item = new ToolStripMenuItem(items[i] + (i == index ? "   \u2713" : "")) { Padding = new Padding(Ui.S(4), Ui.S(3), Ui.S(4), Ui.S(3)) };
            item.Click += delegate { SelectedIndex = pick; };
            menu.Items.Add(item);
        }
        menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
        menu.Show(this, new Point(Width - menu.PreferredSize.Width, Height - Ui.S(2)));
    }
    protected override void OnClick(EventArgs e) { base.OnClick(e); Open(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Down) SelectedIndex = index + 1;
        else if (e.KeyCode == Keys.Up) SelectedIndex = index - 1;
        else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Open();
    }
    protected override void Draw(Graphics g)
    {
        int h = Ui.S(32), mid = Height / 2;
        if (asKeys > 0)
        {
            Theme.Chevron(g, Width - Ui.S(10), mid, Soft);
            int used = Theme.Keys(g, asKeys == 2 ? new[] { items[index], items[index] } : new[] { items[index] }, Width - Ui.S(22), mid, Over ? Theme.Hover : Theme.Fill, Ink);
            Ring(g, new RectangleF(Width - used - Ui.S(26), mid - h / 2, used + Ui.S(26), h), Ui.S(8));
            return;
        }
        int w = Wide();
        var r = new Rectangle(Width - w, mid - h / 2, w, h);
        Shapes.Panel(g, r, Ui.S(8), Over ? Theme.Hover : Theme.Fill, Color.Empty, 0);
        TextRenderer.DrawText(g, items[index], Theme.Small, new Rectangle(r.X + Ui.S(10), r.Y, r.Width - Ui.S(30), h), Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        Theme.Chevron(g, r.Right - Ui.S(14), mid, Soft);
        Ring(g, r, Ui.S(8));
    }
}

class Slider : Drawn
{
    readonly int min, max, step;
    readonly Func<int, string> label;
    int at;
    public event EventHandler ValueChanged;
    public Slider(int lowest, int highest, int by, Func<int, string> describe) { min = lowest; max = highest; step = by; label = describe; at = lowest; AccessibleRole = AccessibleRole.Slider; }
    public int Value
    {
        get { return at; }
        set { value = Math.Max(min, Math.Min(max, value)); AccessibleDescription = label(value); if (at == value) return; at = value; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
    }
    int Knob { get { return Ui.S(16); } }
    int Track { get { return Width - Ui.S(46) - Knob; } }
    void Follow(int x) { float f = (x - Knob / 2f) / Track; Value = min + (int)Math.Round(f * (max - min) / step) * step; }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) Follow(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (e.Button == MouseButtons.Left) Follow(e.X); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || k == Keys.Up || k == Keys.Down || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value = at - step;
        else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value = at + step;
    }
    protected override void Draw(Graphics g)
    {
        float y = Height / 2f, line = Ui.S(4), k = Knob, x = (at - min) / (float)(max - min) * Track;
        Color ink = Ink;
        Shapes.Pill(g, new RectangleF(k / 2, y - line / 2, Track, line), Theme.Dark ? Theme.Hover : Theme.Line);
        if (x > line) Shapes.Pill(g, new RectangleF(k / 2, y - line / 2, x, line), ink);
        Shapes.Pill(g, new RectangleF(x, y - k / 2, k - 0.01f, k), ink);
        Ring(g, new RectangleF(Math.Max(0, x - Ui.S(2)), y - k / 2 - Ui.S(2), k + Ui.S(4), k + Ui.S(4)), k / 2 + Ui.S(2));
        TextRenderer.DrawText(g, label(at), Theme.Small, new Rectangle(Width - Ui.S(46), 0, Ui.S(46), Height), Soft, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}

// Shows a key combination. Click it, then press the keys you want.
class KeysBox : Drawn
{
    string text = "", note;
    readonly bool fixedKeys;
    public event Action<Keys> Picked;
    public KeysBox(bool readOnly) { fixedKeys = readOnly; TabStop = !readOnly; SetStyle(ControlStyles.Selectable, !readOnly); if (!readOnly) Cursor = Cursors.Hand; AccessibleRole = readOnly ? AccessibleRole.StaticText : AccessibleRole.PushButton; }
    public string Combination { get { return text; } set { text = value; note = null; AccessibleDescription = value; Invalidate(); } }
    public string Note { set { note = value; Invalidate(); } }
    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        Keys key = k & Keys.KeyCode, mods = k & Keys.Modifiers;
        if (fixedKeys || key == Keys.Tab && (mods == Keys.None || mods == Keys.Shift)) return base.ProcessCmdKey(ref m, k);
        if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu) return true;
        if (key == Keys.Escape && mods == Keys.None) { Parent.Focus(); ((Form)TopLevelControl).ActiveControl = null; return true; }
        bool function = key >= Keys.F1 && key <= Keys.F24;
        if (function || (mods & (Keys.Control | Keys.Alt)) != 0) { if (Picked != null) Picked(k); }
        else Note = "Add Ctrl or Alt";
        return true;
    }
    protected override void Draw(Graphics g)
    {
        int h = Ui.S(32);
        if (note != null)
        {
            int w = TextRenderer.MeasureText(g, note, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + Ui.S(20);
            var r = new Rectangle(Width - w, (Height - h) / 2, w, h);
            Shapes.Panel(g, r, Ui.S(8), Theme.Back, Theme.Accent, Ui.S(2) * 0.75f);
            TextRenderer.DrawText(g, note, Theme.Small, r, Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return;
        }
        Theme.Keys(g, text.Split(new[] { " + " }, StringSplitOptions.RemoveEmptyEntries), Width, Height / 2, Over && !fixedKeys ? Theme.Hover : Theme.Fill, Ink);
    }
}

class QuietButton : Drawn, IButtonControl
{
    readonly bool main, plain;
    public QuietButton(string label, bool strong, bool bare) { Text = label; main = strong; plain = bare; AccessibleRole = AccessibleRole.PushButton; Cursor = Cursors.Hand; }
    public DialogResult DialogResult { get; set; }
    public void NotifyDefault(bool value) { }
    public void PerformClick() { OnClick(EventArgs.Empty); }
    protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) PerformClick(); }
    protected override void Draw(Graphics g)
    {
        Color face = main ? (Over ? Theme.MainHover : Theme.Main) : Over ? (plain ? Theme.Fill : Theme.Hover) : plain ? Theme.Back : Theme.Fill;
        Shapes.Panel(g, new RectangleF(0, 0, Width, Height), Ui.S(8), face, Color.Empty, 0);
        TextRenderer.DrawText(g, Text, Theme.Small, ClientRectangle, main ? Theme.OnMain : plain ? Theme.Soft : Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        Ring(g, new RectangleF(0, 0, Width, Height), Ui.S(8));
    }
}
