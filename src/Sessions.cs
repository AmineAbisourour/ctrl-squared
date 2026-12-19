// The list of Claude Code sessions on this PC, and the window for picking one to talk to.
// Reads the Claude app's own session records (title, folder, last use). Read only, nothing is sent.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class Session
{
    public string Id, Title, Folder;
    public long LastUsed, LastFocused;
    public bool Archived, IsNew;

    public string When
    {
        get
        {
            if (LastUsed <= 0) return "";
            var t = DateTimeOffset.FromUnixTimeMilliseconds(LastUsed).LocalDateTime;
            int days = (DateTime.Today - t.Date).Days;
            return days <= 0 ? t.ToShortTimeString() : days == 1 ? "Yesterday" : days < 7 ? t.ToString("dddd") : t.ToString("d MMM");
        }
    }
}

static class Sessions
{
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Claude\claude-code-sessions");
    static readonly Dictionary<string, KeyValuePair<DateTime, Session>> cache = new Dictionary<string, KeyValuePair<DateTime, Session>>();

    public static Session New() { return new Session { Id = "", Title = "New session", Folder = "Start fresh", IsNew = true }; }

    public static Session LatestOrNew(List<Session> sorted)
    {
        if (sorted.Count == 0) return New();
        long used = Math.Max(sorted[0].LastUsed, sorted[0].LastFocused);
        double days = (DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeMilliseconds(used)).TotalDays;
        return Config.FreshDays > 0 && days > Config.FreshDays ? New() : sorted[0];
    }

    // Most recently used first.
    public static List<Session> Load()
    {
        lock (cache)
        {
            var found = new List<Session>();
            if (!Directory.Exists(Root)) return found;
            foreach (string file in Directory.GetFiles(Root, "local_*.json", SearchOption.AllDirectories))
            {
                try
                {
                    var stamp = File.GetLastWriteTimeUtc(file);
                    KeyValuePair<DateTime, Session> hit;
                    if (!cache.TryGetValue(file, out hit) || hit.Key != stamp)
                        cache[file] = hit = new KeyValuePair<DateTime, Session>(stamp, Read(file));
                    if (hit.Value != null && !hit.Value.Archived) found.Add(hit.Value);
                }
                catch (Exception e) { Trace.WriteLine(e); } // a record being rewritten right now
            }
            return found.OrderByDescending(s => Math.Max(s.LastUsed, s.LastFocused)).ToList();
        }
    }

    static Session Read(string file)
    {
        string json;
        using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(s, Encoding.UTF8)) json = r.ReadToEnd();
        var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 1000 }.Deserialize<Dictionary<string, object>>(json);
        string id = Str(d, "sessionId");
        if (string.IsNullOrEmpty(id)) return null;
        object archived;
        d.TryGetValue("isArchived", out archived);
        string title = Str(d, "title"), cwd = Str(d, "originCwd") ?? Str(d, "cwd") ?? "";
        return new Session
        {
            Id = id,
            Title = string.IsNullOrEmpty(title) ? "Untitled session" : title,
            Folder = cwd.Contains("scratch-workspaces") ? "No folder" : cwd.TrimEnd('\\', '/').Split('\\', '/').Last(),
            LastUsed = Num(d, "lastActivityAt"),
            LastFocused = Num(d, "lastFocusedAt"),
            Archived = archived is bool && (bool)archived
        };
    }
    static string Str(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v as string : null; }
    static long Num(Dictionary<string, object> d, string k)
    {
        object v;
        return d.TryGetValue(k, out v) && (v is long || v is int || v is decimal || v is double) ? Convert.ToInt64(v) : 0;
    }
}

// The session list, drawn in the same style as the call bar.
// Type to search, arrows to move, Enter to call, Esc to cancel.
class Picker : Form
{
    static readonly int Gap = Ui.S(5), Head = Ui.S(34), RowTall = Ui.S(48), Foot = Ui.S(28);
    const int MaxRows = 6;
    readonly Font big = new Font("Segoe UI", 10.5f), small = new Font("Segoe UI", 8.25f);
    readonly Action<Session> picked;
    readonly IntPtr returnTo;
    readonly List<Session> all;
    readonly int rows;
    List<Session> shown;
    string query = "";
    int selected, top;
    Point lastMouse;
    bool done;

    protected override CreateParams CreateParams
    {
        get { var c = base.CreateParams; c.ExStyle |= 0x80000 | 0x80 | 0x8; return c; } // layered, tool window, topmost
    }

    public Picker(List<Session> sessions, IntPtr userWindow, Action<Session> onPick)
    {
        all = new List<Session>(sessions);
        all.Insert(0, Sessions.New());
        returnTo = userWindow; picked = onPick;
        Text = "Talk to a Claude session";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        rows = Math.Min(MaxRows, all.Count);
        Size = new Size(Ui.S(440), Gap * 2 + Head + Gap + rows * RowTall + Foot);
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Location = new Point(area.Left + (area.Width - Width) / 2, Config.BarNearTop ? area.Top + Ui.S(24) : area.Bottom - Height - Ui.S(24));
        lastMouse = Cursor.Position;
        Deactivate += delegate { Finish(null, false); };
        Filter();
    }

    void Filter()
    {
        string[] words = query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        shown = all.Where(s => words.All(w => (s.Title + " " + s.Folder).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList();
        top = 0;
        Select(words.Length == 0 && shown.Count > 1 ? 1 : 0); // the latest session; "New session" sits just above it
    }

    void Select(int i)
    {
        selected = i;
        if (selected < top) top = selected;
        if (selected >= top + rows) top = selected - rows + 1;
        Render();
    }

    Rectangle Row(int onScreen) { return new Rectangle(Gap, Gap * 2 + Head + onScreen * RowTall, Width - Gap * 2, RowTall); }
    int RowAt(Point p)
    {
        for (int i = 0; i < rows && top + i < shown.Count; i++) if (Row(i).Contains(p)) return top + i;
        return -1;
    }

    public Bitmap Draw()
    {
        var b = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(b))
        using (var ink = new SolidBrush(Color.FromArgb(241, 243, 244)))
        using (var soft = new SolidBrush(Color.FromArgb(178, 181, 186)))
        using (var left = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
        using (var right = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Far, FormatFlags = StringFormatFlags.NoWrap })
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            int bar = 255 - 255 * Config.Transparency / 100;
            Shapes.Panel(g, new RectangleF(0, 0, Width, Height), Ui.S(12), Color.FromArgb(bar, 48, 48, 48), Color.FromArgb(26, 255, 255, 255), Ui.S(1));

            var badge = new Rectangle(Gap, Gap, Head, Head);
            using (var pen = new Pen(ink.Color, Ui.S(2) * 0.9f)) // magnifying glass
            {
                float d = Head * 0.32f, x = badge.X + Head * 0.29f, y = badge.Y + Head * 0.29f;
                pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawEllipse(pen, x, y, d, d);
                g.DrawLine(pen, x + d * 0.88f, y + d * 0.88f, x + d * 1.4f, y + d * 1.4f);
            }
            var box = new RectangleF(badge.Right + Ui.S(8), Gap, Width - badge.Right - Ui.S(24), Head);
            g.DrawString(query == "" ? "Search sessions" : query + "|", big, query == "" ? soft : ink, box, left);

            for (int i = 0; i < rows && top + i < shown.Count; i++)
            {
                var s = shown[top + i];
                var r = Row(i);
                if (top + i == selected) Shapes.Panel(g, new RectangleF(r.X, r.Y + 1, r.Width, r.Height - 2), Ui.S(8), Color.FromArgb(30, 255, 255, 255), Color.Empty, 0);
                int pad = Ui.S(14), side = Ui.S(80);
                g.DrawString(s.Title, big, ink, new RectangleF(r.X + pad, r.Y + Ui.S(5), r.Width - pad * 2 - side, Ui.S(20)), left);
                g.DrawString(s.Folder, small, soft, new RectangleF(r.X + pad, r.Y + Ui.S(25), r.Width - pad * 2 - side, Ui.S(17)), left);
                g.DrawString(s.When, small, soft, new RectangleF(r.Right - pad - side, r.Y, side, r.Height), right);
            }
            if (shown.Count == 0) g.DrawString("No matching sessions", big, soft, new RectangleF(Row(0).X + Ui.S(14), Row(0).Y, Row(0).Width, RowTall), left);
            string more = shown.Count > rows ? (selected + 1) + " of " + shown.Count : "";
            var foot = new RectangleF(Gap + Ui.S(14), Height - Foot - Gap / 2, Width - Gap * 2 - Ui.S(28), Foot);
            g.DrawString("Enter to call   Esc to cancel", small, soft, foot, left);
            g.DrawString(more, small, soft, foot, right);
        }
        return b;
    }

    void Render() { using (var b = Draw()) Shapes.Show(Handle, b); }

    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        base.OnKeyPress(e);
        if (e.KeyChar == '\b') { if (query.Length > 0) query = query.Substring(0, query.Length - 1); }
        else if (!char.IsControl(e.KeyChar)) query += e.KeyChar;
        else return;
        e.Handled = true;
        Filter();
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        int n = shown.Count;
        switch (k & ~Keys.Shift) // Shift may still be held from the shortcut
        {
            case Keys.Escape: Finish(null, true); return true;
            case Keys.Enter: Accept(); return true;
            case Keys.Down: if (n > 0) Select((selected + 1) % n); return true;
            case Keys.Up: if (n > 0) Select((selected + n - 1) % n); return true;
        }
        return base.ProcessCmdKey(ref m, k);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Cursor.Position == lastMouse) return; // the list appeared under a still mouse
        lastMouse = Cursor.Position;
        int i = RowAt(e.Location);
        Cursor = i >= 0 ? Cursors.Hand : Cursors.Default;
        if (i >= 0 && i != selected) Select(i);
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (shown.Count > 0) Select(Math.Max(0, Math.Min(shown.Count - 1, selected - Math.Sign(e.Delta))));
    }
    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = RowAt(e.Location);
        if (e.Button == MouseButtons.Left && i >= 0) { selected = i; Accept(); }
    }

    public void Accept() { if (selected < shown.Count) Finish(shown[selected], true); }

    void Finish(Session s, bool giveBack)
    {
        if (done) return;
        done = true;
        if (giveBack) Focus2.Give(returnTo);
        Close();
        if (s != null) picked(s);
    }
}