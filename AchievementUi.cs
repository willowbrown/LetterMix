using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>A banner that slides down from the top of the window to announce an achievement, then leaves again.</summary>
internal sealed class Toast3D : Control
{
    private readonly Queue<AchievementDef> _queue = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private AchievementDef? _current;
    private float _t; // seconds since this toast began

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;

    private const float SlideIn = 0.3f, Hold = 3.2f, SlideOut = 0.3f;
    private const int TopRest = 8, CardH = 74;

    public Toast3D()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Size = new Size(360, CardH + 12);
        Visible = false;
        _timer.Tick += (_, _) => Step(0.016f);
    }

    protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }

    public void Enqueue(AchievementDef a) { _queue.Enqueue(a); if (_current == null) Next(); }

    private void Next()
    {
        if (_queue.Count == 0) { _current = null; _timer.Stop(); Visible = false; return; }
        _current = _queue.Dequeue(); _t = 0;
        PlaceAt(-Height);
        Visible = true; BringToFront(); _timer.Start();
    }

    private void PlaceAt(int top) { Left = Math.Max(0, (Parent?.ClientSize.Width ?? Width) / 2 - Width / 2); Top = top; }

    private void Step(float dt)
    {
        _t += dt;
        float y;
        if (_t < SlideIn) { float k = _t / SlideIn; k = 1 - (1 - k) * (1 - k); y = -Height + (TopRest + Height) * k; }
        else if (_t < SlideIn + Hold) y = TopRest;
        else if (_t < SlideIn + Hold + SlideOut) { float k = (_t - SlideIn - Hold) / SlideOut; y = TopRest - (TopRest + Height) * k * k; }
        else { Next(); return; }
        PlaceAt((int)y);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme;
        g.Clear(p?.Bg ?? BackColor);
        if (_current == null || p == null) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var face = Block3D.Draw(g, new RectangleF(3, 3, Width - 8, CardH - 6), 6f, 12f, p.Tile, p.Edge);
        AchievementList.DrawMedal(g, new RectangleF(face.X + 12, face.Y + (face.Height - 40) / 2, 40, 40), true, p);
        using var small = new Font("Segoe UI", 8.5f, FontStyle.Bold);
        using var title = new Font("Segoe UI", 12f, FontStyle.Bold);
        using var desc = new Font("Segoe UI", 9f);
        using var acc = new SolidBrush(p.Accent);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        g.DrawString("ACHIEVEMENT UNLOCKED", small, acc, face.X + 66, face.Y + 6);
        g.DrawString(_current.Title, title, ink, face.X + 66, face.Y + 21);
        g.DrawString(_current.Description, desc, mut, new RectangleF(face.X + 66, face.Y + 44, face.Width - 76, 20));
    }
}

/// <summary>Scrollable list of every achievement, earned ones in colour and the rest greyed out.</summary>
internal sealed class AchievementList : Control
{
    private const int RowH = 66;
    private int _scroll;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;

    public AchievementList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        TabStop = false;
    }

    private int Max => Math.Max(0, Achievements.All.Length * RowH + 8 - Height);

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        _scroll = Math.Clamp(_scroll - Math.Sign(e.Delta) * RowH, 0, Max);
        Invalidate();
        base.OnMouseWheel(e);
    }

    public void Scroll(int rows) { _scroll = Math.Clamp(_scroll + rows * RowH, 0, Max); Invalidate(); }

    public static void DrawMedal(Graphics g, RectangleF r, bool earned, Palette p)
    {
        Color top = earned ? Color.FromArgb(240, 180, 30) : p.Edge;
        using (var sh = new SolidBrush(Color.FromArgb(earned ? 70 : 40, 0, 0, 0))) g.FillEllipse(sh, r.X + 1, r.Y + 4, r.Width, r.Height);
        using (var side = new SolidBrush(Block3D.Mix(top, Color.Black, 0.4f))) g.FillEllipse(side, r.X, r.Y + 3, r.Width, r.Height - 2);
        using (var gb = new LinearGradientBrush(r, Block3D.Mix(top, Color.White, 0.35f), top, 90f)) g.FillEllipse(gb, r.X, r.Y, r.Width, r.Height - 2);
        using var pen = new Pen(earned ? Color.White : p.Muted, Math.Max(2f, r.Width / 12f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        float cx = r.X + r.Width / 2, cy = r.Y + (r.Height - 2) / 2, s = r.Width / 4f;
        if (earned) g.DrawLines(pen, new[] { new PointF(cx - s, cy), new PointF(cx - s / 3, cy + s * 0.8f), new PointF(cx + s, cy - s * 0.7f) });
        else
        {   // padlock
            using var b = new SolidBrush(p.Muted);
            g.FillRectangle(b, cx - s * 0.8f, cy - s * 0.1f, s * 1.6f, s * 1.2f);
            g.DrawArc(pen, cx - s * 0.55f, cy - s * 1.1f, s * 1.1f, s * 1.5f, 180, 180);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var title = new Font("Segoe UI", 11f, FontStyle.Bold);
        using var desc = new Font("Segoe UI", 9.5f);
        using var small = new Font("Segoe UI", 8.5f);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        var far = new StringFormat { Alignment = StringAlignment.Far };
        for (int i = 0; i < Achievements.All.Length; i++)
        {
            float y = 4 + i * RowH - _scroll;
            if (y + RowH < 0 || y > Height) continue;
            var a = Achievements.All[i];
            bool got = Achievements.Has(a.Id);
            var face = Block3D.Draw(g, new RectangleF(6, y, Width - 24, RowH - 14), 5f, 10f, got ? p.Tile : Block3D.Mix(p.Tile, p.Bg, 0.55f), p.Edge);
            DrawMedal(g, new RectangleF(face.X + 10, face.Y + (face.Height - 34) / 2, 34, 34), got, p);
            g.DrawString(a.Title, title, got ? ink : mut, face.X + 56, face.Y + 4);
            g.DrawString(a.Description, desc, mut, face.X + 56, face.Y + 26);
            if (Achievements.When(a.Id) is { } d) g.DrawString($"{d:d MMM yyyy}", small, mut, new RectangleF(face.X, face.Y + 6, face.Width - 12, 16), far);
        }
        if (Max > 0)
        {   // scroll bar
            float track = Height - 8, thumb = Math.Max(30, track * Height / (Achievements.All.Length * RowH + 8f));
            float ty = 4 + (track - thumb) * _scroll / Max;
            using var b = new SolidBrush(p.Edge);
            g.FillRectangle(b, Width - 8, ty, 5, thumb);
        }
    }
}

internal static class AchievementsDialog
{
    public static void Show(IWin32Window owner, Palette p)
    {
        using var f = Dialogs.NewDialog("Achievements", new Size(520, 600), p);
        f.Controls.Add(new Label { Text = "Achievements", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(330, 40) });
        f.Controls.Add(new Label
        {
            Text = $"{Achievements.Count} of {Achievements.All.Length}", ForeColor = p.Muted, TextAlign = ContentAlignment.MiddleRight,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold), Location = new Point(350, 18), Size = new Size(140, 30),
        });
        var list = new AchievementList { Theme = p, Location = new Point(16, 60), Size = new Size(480, 440), BackColor = p.Bg };
        f.Controls.Add(list);
        var close = Dialogs.NewButton("Close", p, true);
        close.DialogResult = DialogResult.OK;
        close.Location = new Point(520 - close.Width - 16, 512);
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        f.KeyPreview = true;
        f.KeyDown += (_, e) => { if (e.KeyCode == Keys.Down) list.Scroll(1); else if (e.KeyCode == Keys.Up) list.Scroll(-1); };
        f.ShowDialog(owner);
    }
}
