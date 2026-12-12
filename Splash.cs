using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>
/// The start-up screen: the title spelled out by tiles that pop in one after another, a loading bar, and the version.
/// Click it or press a key to skip the wait once the game is loaded.
/// </summary>
internal sealed class SplashForm : Form
{
    private static readonly Color Bg = Color.FromArgb(29, 28, 34), Ink = Color.FromArgb(241, 236, 224),
        Tile = Color.FromArgb(52, 50, 61), Edge = Color.FromArgb(18, 17, 22), Accent = Color.FromArgb(240, 138, 93), Muted = Color.FromArgb(164, 159, 144);

    private const string Line1 = "LETTER", Line2 = "MIX";
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private float _progress;      // 0..1, set from outside as loading advances
    private bool _skip;

    public SplashForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(520, 320);
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Bg;
        DoubleBuffered = true;
        Opacity = 0;
        KeyPreview = true;
        _timer.Tick += (_, _) => Invalidate();
        _timer.Start();
        Click += (_, _) => _skip = true;
        KeyDown += (_, _) => _skip = true;
    }

    protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }

    // a thin accent frame so the borderless window has an edge
    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; return cp; } } // drop shadow

    public void SetProgress(float p) { _progress = Math.Clamp(p, 0, 1); }

    /// <summary>Keeps the splash alive (animating) for at least <paramref name="seconds"/> from when it opened, then fades it out.</summary>
    public void Finish(float seconds)
    {
        while (_clock.Elapsed.TotalSeconds < seconds && !_skip)
        {
            _progress = Math.Max(_progress, (float)Math.Min(1.0, _clock.Elapsed.TotalSeconds / seconds));
            Application.DoEvents();
            Thread.Sleep(8);
        }
        _progress = 1;
        Invalidate(); Application.DoEvents();
        for (int i = 10; i >= 0; i--) { Opacity = i / 10.0; Application.DoEvents(); Thread.Sleep(18); }
        _timer.Stop();
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        double t = _clock.Elapsed.TotalSeconds;
        if (Opacity < 1 && t < 1.5) Opacity = Math.Min(1.0, t / 0.2); // fade in
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        using (var pen = new Pen(Color.FromArgb(70, Accent), 2f)) g.DrawRectangle(pen, 1, 1, Width - 3, Height - 3);

        DrawRow(g, Line1, 54, 58, 0.0, t);
        DrawRow(g, Line2, 128, 58, 0.12 * Line1.Length, t);

        using var small = new Font("Segoe UI", 9.5f);
        using var mut = new SolidBrush(Muted);
        var center = new StringFormat { Alignment = StringAlignment.Center };
        double fade = Math.Clamp((t - 1.1) / 0.4, 0, 1);
        using (var inkFade = new SolidBrush(Color.FromArgb((int)(255 * fade), Ink)))
        using (var f = new Font("Segoe UI", 11f, FontStyle.Bold))
            g.DrawString("by Wil Brown", f, inkFade, new RectangleF(0, 206, Width, 24), center);

        // loading bar
        var bar = new RectangleF(110, 262, Width - 220, 10);
        using (var gp = Block3D.Rounded(bar, 5f)) using (var gb = new LinearGradientBrush(bar, Block3D.Mix(Edge, Color.Black, 0.4f), Block3D.Mix(Edge, Color.White, 0.1f), 90f)) g.FillPath(gb, gp);
        var fill = new RectangleF(bar.X, bar.Y, Math.Max(10f, bar.Width * _progress), bar.Height);
        using (var fp = Block3D.Rounded(fill, 5f)) using (var fb = new LinearGradientBrush(fill, Block3D.Mix(Accent, Color.White, 0.35f), Block3D.Mix(Accent, Color.Black, 0.18f), 90f)) g.FillPath(fb, fp);
        g.DrawString(_progress >= 1 ? "Ready" : "Loading words…", small, mut, new RectangleF(0, 278, Width, 20), center);
        g.DrawString(CreditsView.Version(), small, mut, new RectangleF(0, 296, Width, 20), center);
    }

    private static void DrawRow(Graphics g, string text, float y, float size, double startAt, double t)
    {
        float gap = 10, total = text.Length * size + (text.Length - 1) * gap, x0 = (520 - total) / 2f;
        using var font = new Font("Segoe UI", size * 0.5f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < text.Length; i++)
        {
            double local = t - (startAt + 0.12 * i) - 0.1;
            if (local <= 0) continue;
            double pop = Math.Min(1.0, local / 0.28);
            float scale = (float)(1 + 1.70158 * Math.Pow(pop - 1, 3) + 0.70158 * Math.Pow(pop - 1, 2)); // overshoot, then settle
            float hop = local < 0.5 ? (float)(Math.Sin(local / 0.5 * Math.PI) * 16) : 0;
            float s = size * Math.Clamp(scale, 0f, 1.25f);
            var face = new RectangleF(x0 + i * (size + gap) + (size - s) / 2f, y + (size - s) / 2f - hop, s, s);
            bool accent = text == Line2;
            var top = Block3D.Draw(g, face, s * 0.16f, s * 0.2f, accent ? Accent : Tile, accent ? Block3D.Mix(Accent, Color.Black, 0.45f) : Edge, 0f, 0f, true);
            using var sh = new SolidBrush(Color.FromArgb(60, 0, 0, 0));
            using var b = new SolidBrush(accent ? Color.White : Ink);
            g.DrawString(text[i].ToString(), font, sh, new RectangleF(top.X + 1.5f, top.Y + 2f, top.Width, top.Height), fmt);
            g.DrawString(text[i].ToString(), font, b, top, fmt);
        }
    }
}
