using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>
/// Prestige: after clearing all 12 levels you may start over for a permanent star. Each star adds
/// 10% to every word's points and 3 seconds to every level clock (up to 10 stars of time).
/// Kept in <c>prestige.txt</c>. Daily challenges ignore the bonuses so everyone plays the same puzzle.
/// </summary>
internal static class Prestige
{
    public const int PointsPercentPerStar = 10, SecondsPerStar = 3, MaxTimeStars = 10;

    private static int _stars;
    private static bool _loaded;
    private static string FilePath => Profiles.PathFor("prestige.txt");

    public static int Stars { get { Load(); return _stars; } }
    public static int BonusPercent => Stars * PointsPercentPerStar;
    public static int BonusSeconds => Math.Min(Stars, MaxTimeStars) * SecondsPerStar;
    public static int PercentFor(int stars) => stars * PointsPercentPerStar;
    public static int SecondsFor(int stars) => Math.Min(stars, MaxTimeStars) * SecondsPerStar;

    public static void Reload() { _stars = 0; _loaded = false; }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try { if (File.Exists(FilePath) && int.TryParse(File.ReadAllText(FilePath).Trim(), out var n)) _stars = Math.Max(0, n); }
        catch { }
    }

    public static void Add()
    {
        Load();
        _stars++;
        try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!); File.WriteAllText(FilePath, _stars.ToString()); }
        catch { }
    }

    public static void DrawStar(Graphics g, float cx, float cy, float r, Color fill, Color edge)
    {
        var pts = new PointF[10];
        for (int i = 0; i < 10; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 5; float rr = i % 2 == 0 ? r : r * 0.45f;
            pts[i] = new PointF(cx + (float)Math.Cos(a) * rr, cy + (float)Math.Sin(a) * rr);
        }
        using var shadow = new SolidBrush(Color.FromArgb(50, 0, 0, 0));
        g.TranslateTransform(0, 2.5f); g.FillPolygon(shadow, pts); g.ResetTransform();
        using var b = new LinearGradientBrush(new RectangleF(cx - r, cy - r, r * 2, r * 2), Block3D.Mix(fill, Color.White, 0.4f), fill, 90f);
        using var pen = new Pen(edge, 1.5f) { LineJoin = LineJoin.Round };
        g.FillPolygon(b, pts); g.DrawPolygon(pen, pts);
    }
}

internal sealed class PrestigeView : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Cleared { get; set; }

    public PrestigeView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var big = new Font("Segoe UI", 26f, FontStyle.Bold);
        using var head = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var body = new Font("Segoe UI", 10f);
        using var small = new Font("Segoe UI", 9f);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        using var acc = new SolidBrush(p.Accent);
        var gold = Color.FromArgb(240, 180, 30);
        int stars = Prestige.Stars;
        var center = new StringFormat { Alignment = StringAlignment.Center };

        // star banner
        var banner = Block3D.Draw(g, new RectangleF(4, 4, Width - 14, 110), 8f, 14f, p.Tile, p.Edge);
        int shown = Math.Min(stars, 10);
        if (stars == 0)
        {
            for (int i = 0; i < 5; i++) Prestige.DrawStar(g, banner.X + banner.Width / 2 + (i - 2) * 50, banner.Y + 36, 19, Block3D.Mix(p.Edge, p.Bg, 0.3f), p.Edge);
            g.DrawString("No prestige stars yet", head, mut, new RectangleF(banner.X, banner.Y + 66, banner.Width, 24), center);
        }
        else
        {
            float step = Math.Min(44, (banner.Width - 40) / Math.Max(shown, 1));
            for (int i = 0; i < shown; i++) Prestige.DrawStar(g, banner.X + banner.Width / 2 + (i - (shown - 1) / 2f) * step, banner.Y + 36, 18, gold, Block3D.Mix(gold, Color.Black, 0.35f));
            g.DrawString($"Prestige {stars}", head, ink, new RectangleF(banner.X, banner.Y + 66, banner.Width, 24), center);
        }

        // bonuses now / next
        float colW = (Width - 14 - 12) / 2f, y = 134;
        void Card(float x, string title, int s, bool next)
        {
            var f = Block3D.Draw(g, new RectangleF(x, y, colW, 112), 6f, 10f, next ? Block3D.Mix(p.Tile, p.Accent, 0.12f) : p.Tile, p.Edge);
            g.DrawString(title, small, mut, f.X + 14, f.Y + 8);
            g.DrawString($"+{Prestige.PercentFor(s)}% points", head, next ? acc : ink, f.X + 14, f.Y + 32);
            g.DrawString($"+{Prestige.SecondsFor(s)} seconds a level", head, next ? acc : ink, f.X + 14, f.Y + 58);
            if (next && s > Prestige.MaxTimeStars) g.DrawString("(time bonus is maxed)", small, mut, f.X + 14, f.Y + 84);
        }
        Card(4, "NOW", stars, false);
        Card(4 + colW + 12, "NEXT STAR", stars + 1, true);

        // rules
        g.DrawString("Clear all 12 levels, then prestige to start again from level 1. You keep your points,\npower-ups, achievements, stats and high scores; levels lock again and your run restarts.\nDaily challenges ignore prestige bonuses so every player faces the same puzzle.",
                     small, mut, new RectangleF(6, 262, Width - 16, 64));

        bool ready = Cleared >= Game.Levels.Length;
        var bar = Block3D.Draw(g, new RectangleF(4, 336, Width - 14, 36), 5f, 9f, ready ? Block3D.Mix(p.Tile, Color.FromArgb(60, 180, 110), 0.3f) : p.Tile, p.Edge);
        g.DrawString(ready ? "Ready: all 12 levels cleared" : $"Levels cleared this run: {Cleared} / {Game.Levels.Length}", head, ready ? ink : mut,
                     new RectangleF(bar.X, bar.Y + 6, bar.Width, 24), center);
    }
}

internal static class PrestigeDialog
{
    /// <summary>Returns true when the player confirms the prestige. <paramref name="offer"/> frames it as a reward for finishing the run.</summary>
    public static bool Show(IWin32Window owner, Palette p, int levelsCleared, bool offer)
    {
        using var f = Dialogs.NewDialog("Prestige", new Size(520, 560), p);
        f.Controls.Add(new Label
        {
            Text = offer ? "You beat all 12 levels!" : "Prestige", Font = new Font("Segoe UI", 18f, FontStyle.Bold),
            Location = new Point(16, 12), Size = new Size(488, 40),
        });
        f.Controls.Add(new PrestigeView { Theme = p, Cleared = levelsCleared, Location = new Point(16, 60), Size = new Size(488, 384), BackColor = p.Bg });

        var msg = new Label { ForeColor = p.Muted, Location = new Point(16, 452), Size = new Size(488, 24) };
        f.Controls.Add(msg);

        bool ready = levelsCleared >= Game.Levels.Length, armed = false;
        var go = Dialogs.NewButton("Prestige", p, true);
        var close = Dialogs.NewButton(offer ? "Not now" : "Close", p, false);
        close.DialogResult = DialogResult.Cancel;
        close.Location = new Point(520 - close.Width - 16, 484);
        go.Location = new Point(close.Left - go.Width - 10, 484);
        var disarm = new System.Windows.Forms.Timer { Interval = 4000 };
        disarm.Tick += (_, _) => { armed = false; disarm.Stop(); go.Text = "Prestige"; msg.Text = ""; };
        go.Click += (_, _) =>
        {
            if (!ready) { msg.Text = "Clear all 12 levels in a run first."; msg.ForeColor = p.Accent; return; }
            if (!armed)
            {
                armed = true; disarm.Start(); go.Text = "Sure?";
                msg.Text = "Click again to restart at level 1 and earn a star."; msg.ForeColor = p.Accent;
                return;
            }
            f.DialogResult = DialogResult.OK;
        };
        f.FormClosed += (_, _) => disarm.Dispose();
        f.CancelButton = close;
        f.Controls.Add(go); f.Controls.Add(close);
        return f.ShowDialog(owner) == DialogResult.OK;
    }
}
