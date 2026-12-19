# Draws app.ico and compiles CtrlSquared.exe with the C# compiler that ships with Windows.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.IO;
public static class IconMaker {
    static GraphicsPath Round(float x, float y, float w, float h, float r) {
        var p = new GraphicsPath(); float d = r * 2;
        p.AddArc(x, y, d, d, 180, 90); p.AddArc(x + w - d, y, d, d, 270, 90);
        p.AddArc(x + w - d, y + h - d, d, d, 0, 90); p.AddArc(x, y + h - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    static void Solid(Graphics g, GraphicsPath p, Color c) { using (p) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    // A gray keyboard key with a C and a small 2. Small sizes drop the 2 for a square dot, which stays readable.
    public static Bitmap Draw(int s) {
        var b = new Bitmap(s, s); float u = s / 64f; bool small = s < 40;
        using (var g = Graphics.FromImage(b)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.ScaleTransform(u, u);
            Solid(g, Round(1, 1, 62, 62, 15), Color.FromArgb(94, 94, 94)); // a light edge, so it shows on a dark taskbar
            Solid(g, Round(3, 3, 58, 58, 13), Color.FromArgb(38, 38, 38));
            if (!small) Solid(g, Round(8, 6, 48, 46, 11), Color.FromArgb(66, 66, 66));
            using (var pen = new Pen(Color.FromArgb(240, 240, 240), small ? 8.5f : 5.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) {
                if (small) { g.DrawArc(pen, 14, 20, 27, 27, 50, 260); Solid(g, Round(42, 11, 12, 12, 3), Color.FromArgb(240, 240, 240)); }
                else {
                    g.DrawArc(pen, 15, 20, 20, 20, 48, 264);
                    pen.Width = 3.6f;
                    using (var p = new GraphicsPath()) { p.AddArc(38.2f, 12.5f, 9, 9, 190, 200); p.AddLine(46.3f, 19.6f, 38.7f, 26.5f); p.AddLine(38.7f, 26.5f, 48, 26.5f); g.DrawPath(pen, p); }
                }
            }
        }
        return b;
    }
    static byte[] Dib(Bitmap b) {
        int s = b.Width, mask = (s + 31) / 32 * 4; var m = new MemoryStream(); var w = new BinaryWriter(m);
        w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(s * s * 4 + mask * s); w.Write(0L); w.Write(0L);
        for (int y = s - 1; y >= 0; y--) for (int x = 0; x < s; x++) w.Write(b.GetPixel(x, y).ToArgb());
        w.Write(new byte[mask * s]); return m.ToArray();
    }
    public static void Save(string path) {
        int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 256 }; var data = new List<byte[]>();
        foreach (int s in sizes) using (var b = Draw(s)) {
            if (s < 256) data.Add(Dib(b));
            else { var m = new MemoryStream(); b.Save(m, System.Drawing.Imaging.ImageFormat.Png); data.Add(m.ToArray()); }
        }
        using (var w = new BinaryWriter(File.Create(path))) {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) {
                byte s = (byte)(sizes[i] % 256); w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write(data[i].Length); w.Write(at); at += data[i].Length;
            }
            foreach (var d in data) w.Write(d);
        }
    }
}
'@
[IconMaker]::Save("$PSScriptRoot\app.ico")
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /target:winexe /out:CtrlSquared.exe /win32icon:app.ico '/resource:app.ico,app.ico' "/lib:$fw\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll (Get-ChildItem src\*.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
'Built CtrlSquared.exe'
