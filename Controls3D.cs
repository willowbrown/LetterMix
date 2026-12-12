using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

using Hidden = DesignerSerializationVisibilityAttribute;

/// <summary>A keycap-style button: lifts on hover, sinks when pressed.</summary>
internal sealed class Button3D : Control, IButtonControl
{
    private const float Depth = 6f;
    private bool _hot, _down;

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color TopColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color InkColor { get; set; } = Color.Black;
    [Hidden(DesignerSerializationVisibility.Hidden)] public DialogResult DialogResult { get; set; }

    public Button3D()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false); // clicking a button must not take the keyboard focus from the window
        TabStop = false;
        Cursor = Cursors.Hand;
        Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        Resize_();
    }

    public void SetColors(Color top, Color side, Color ink) { TopColor = top; SideColor = side; InkColor = ink; Invalidate(); }

    private void Resize_()
    {
        var m = TextRenderer.MeasureText(Text.Length == 0 ? " " : Text, Font);
        Size = new Size(m.Width + 26, 54);
    }

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Resize_(); Invalidate(); }
    protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Resize_(); }
    protected override void OnMouseEnter(EventArgs e) { _hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool fire = _down && ClientRectangle.Contains(e.Location);
        _down = false; Invalidate();
        base.OnMouseUp(e);
        if (fire) OnClick(EventArgs.Empty);
    }

    protected override void OnClick(EventArgs e)
    {
        if (DialogResult != DialogResult.None && FindForm() is { } f) f.DialogResult = DialogResult;
        base.OnClick(e);
    }

    public void NotifyDefault(bool value) { }
    public void PerformClick() => OnClick(EventArgs.Empty);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var face = new RectangleF(3, 3, Width - 7, Height - Depth - 12);
        var top = Block3D.Draw(g, face, Depth, 10f, TopColor, SideColor, _hot && !_down ? 2f : 0f, _down ? Depth * 0.85f : 0f);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sh = new SolidBrush(Color.FromArgb(40, 0, 0, 0));
        using var ink = new SolidBrush(InkColor);
        g.DrawString(Text, Font, sh, new RectangleF(top.X + 1, top.Y + 1.5f, top.Width, top.Height), fmt);
        g.DrawString(Text, Font, ink, top, fmt);
    }
}

/// <summary>A glossy tube that fills left to right inside a recessed groove.</summary>
internal sealed class Bar3D : Control
{
    private float _value;
    [Hidden(DesignerSerializationVisibility.Hidden)] public float Value { get => _value; set { _value = Math.Clamp(value, 0f, 1f); Invalidate(); } }
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color TrackColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color FillColor { get; set; } = Color.Orange;

    public Bar3D() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 3, Width - 3, Math.Max(8, Height - 7));
        float rad = r.Height / 2f;

        // recessed groove: dark at the top edge, light lip along the bottom
        using (var lip = Block3D.Rounded(new RectangleF(r.X, r.Y + 1.5f, r.Width, r.Height), rad))
        using (var lb = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
            g.FillPath(lb, lip);
        using (var groove = Block3D.Rounded(r, rad))
        using (var gb = new LinearGradientBrush(r, Block3D.Mix(TrackColor, Color.Black, 0.35f), Block3D.Mix(TrackColor, Color.White, 0.05f), 90f))
            g.FillPath(gb, groove);

        if (_value <= 0f) return;
        float w = Math.Max(r.Height, r.Width * _value);
        var fill = new RectangleF(r.X, r.Y, w, r.Height);
        using (var fp = Block3D.Rounded(fill, rad))
        using (var fb = new LinearGradientBrush(fill, Block3D.Mix(FillColor, Color.White, 0.35f), Block3D.Mix(FillColor, Color.Black, 0.18f), 90f))
        {
            g.FillPath(fb, fp);
            g.SetClip(fp);
            using var gloss = new SolidBrush(Color.FromArgb(60, 255, 255, 255));
            g.FillRectangle(gloss, fill.X, fill.Y, fill.Width, fill.Height * 0.42f);
            g.ResetClip();
        }
    }
}

/// <summary>Text with an extruded, solid-looking depth, used for the title.</summary>
internal sealed class ExtrudedLabel : Control
{
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color FaceColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public int Extrude { get; set; } = 6;

    public ExtrudedLabel() => SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
        using var fmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        var area = new RectangleF(2, 0, Width - 2 - Extrude, Height - Extrude);
        for (int i = Extrude; i >= 1; i--)
        {
            using var b = new SolidBrush(Block3D.Mix(SideColor, Color.Black, 0.25f * (1f - (float)i / Extrude)));
            g.DrawString(Text, Font, b, new RectangleF(area.X + i * 0.8f, area.Y + i * 0.8f, area.Width, area.Height), fmt);
        }
        using var face = new SolidBrush(FaceColor);
        g.DrawString(Text, Font, face, area, fmt);
    }
}

internal enum SlotKind { Hidden, Found, FullWord, Missed }
internal readonly record struct Slot(string Text, SlotKind Kind);

/// <summary>Scrollable grid of word slots drawn as little blocks: raised once found, sunk while hidden.</summary>
internal sealed class WordBoard : ScrollableControl
{
    private const float CellW = 112, CellH = 26, Depth = 4, GapX = 8, GapY = 12;
    private List<Slot> _slots = new();
    private int _pulseIdx = -1;
    private readonly System.Diagnostics.Stopwatch _pulse = new();
    private readonly System.Windows.Forms.Timer _pulseTimer = new() { Interval = 15 };
    private const float PulseSeconds = 0.75f, TopPad = 20;
    private readonly ParticleSystem _sparks = new() { Gravity = 600f };

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color TopColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color InkColor { get; set; } = Color.Black;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color MutedColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color AccentColor { get; set; } = Color.Orange;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color BadColor { get; set; } = Color.Red;

    public WordBoard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        AutoScroll = true;
        Font = new Font("Segoe UI", 9.5f);
        _pulseTimer.Tick += (_, _) =>
        {
            if (_pulse.Elapsed.TotalSeconds >= PulseSeconds) { _pulse.Reset(); _pulseIdx = -1; }
            bool alive = _sparks.Active && _sparks.Update();
            if (!_pulse.IsRunning && !alive) _pulseTimer.Stop();
            Invalidate();
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _pulseTimer.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Makes the slot showing <paramref name="text"/> pop up with a ring, scrolling it into view first.</summary>
    public void Pulse(string text)
    {
        int i = _slots.FindIndex(s => s.Text == text);
        if (i < 0) return;
        float y = TopPad + i / Columns * (CellH + Depth + GapY);
        int viewTop = -AutoScrollPosition.Y;
        if (y < viewTop || y + CellH + Depth + 24 > viewTop + ClientSize.Height)
            AutoScrollPosition = new Point(0, (int)Math.Max(0, y - 24));
        _pulseIdx = i;
        float x0 = (ClientSize.Width - (Columns * (CellW + GapX) - GapX)) / 2f;
        float cx = x0 + i % Columns * (CellW + GapX) + CellW / 2f, cy = y + CellH / 2f + AutoScrollPosition.Y;
        if (Prefs.Particles) _sparks.Burst(cx + AutoScrollPosition.X * 0, cy, 22, new[] { AccentColor, Color.White, Color.FromArgb(255, 215, 64), Color.FromArgb(120, 220, 150) }, 0.75f);
        _pulse.Restart();
        _pulseTimer.Start();
        Invalidate();
    }

    public void SetSlots(IEnumerable<Slot> slots) { _slots = slots.ToList(); UpdateExtent(); Invalidate(); }

    private int Columns => Math.Max(1, (int)((ClientSize.Width - 8 + GapX) / (CellW + GapX)));

    private void UpdateExtent()
    {
        int rows = (_slots.Count + Columns - 1) / Columns;
        AutoScrollMinSize = new Size(0, (int)(rows * (CellH + Depth + GapY) + TopPad + 6));
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateExtent(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);

        int cols = Columns;
        float x0 = (ClientSize.Width - (cols * (CellW + GapX) - GapX)) / 2f;
        using var boldFont = new Font(Font, FontStyle.Bold);
        using var fmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
        float clipTop = e.ClipRectangle.Top - AutoScrollPosition.Y - 20, clipBottom = e.ClipRectangle.Bottom - AutoScrollPosition.Y + 20;

        for (int i = 0; i < _slots.Count; i++)
        {
            float x = x0 + i % cols * (CellW + GapX), y = TopPad + i / cols * (CellH + Depth + GapY);
            if (y + CellH + Depth < clipTop || y > clipBottom) continue;
            var s = _slots[i];
            bool raised = s.Kind is SlotKind.Found or SlotKind.FullWord;
            var top = s.Kind == SlotKind.FullWord ? AccentColor : TopColor;
            float pp = i == _pulseIdx && _pulse.IsRunning ? (float)(_pulse.Elapsed.TotalSeconds / PulseSeconds) : -1f;
            float pop = pp >= 0 ? 14f * (float)Math.Sin(Math.PI * Math.Min(1f, pp * 1.4f)) : 0f;
            var rect = Block3D.Draw(g, new RectangleF(x, y, CellW, CellH), Depth, 7f, top, SideColor, pop, raised ? 0f : Depth * 0.85f, shadow: raised);
            if (pp >= 0)
            {
                using var ringPath = Block3D.Rounded(RectangleF.Inflate(rect, pp * 16, pp * 12), 7f + pp * 10);
                using var ring = new Pen(Color.FromArgb((int)(220 * (1 - pp)), AccentColor), 3f);
                g.DrawPath(ring, ringPath);
            }
            var ink = s.Kind switch { SlotKind.FullWord => Color.White, SlotKind.Found => InkColor, SlotKind.Missed => BadColor, _ => MutedColor };
            using var b = new SolidBrush(ink);
            g.DrawString(s.Text, raised || s.Kind == SlotKind.Missed ? boldFont : Font, b,
                         new RectangleF(rect.X + 8, rect.Y, rect.Width - 8, rect.Height), fmt);
        }

        g.ResetTransform();
        _sparks.Draw(g);
    }
}

/// <summary>The high score table: each entry is a raised slab, the top three with a coin for their rank.</summary>
internal sealed class ScoreTable : Control
{
    public const float SlabH = 28, Depth = 5, Gap = 9, HeaderH = 26;
    public static int HeightFor(int rows) => (int)(HeaderH + rows * (SlabH + Depth + Gap) + 6);

    private readonly IReadOnlyList<HighScoreEntry> _list;
    private readonly HighScoreEntry? _highlight;
    private readonly Palette _p;

    public ScoreTable(IReadOnlyList<HighScoreEntry> list, HighScoreEntry? highlight, Palette p)
    {
        _list = list; _highlight = highlight; _p = p;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = p.Bg;
        Font = new Font("Segoe UI", 10.5f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        // columns: x offset and width inside the slab
        float w = Width - 8f;
        float[] cx = { 12, 56, w * 0.50f, w * 0.68f, w * 0.80f };
        float[] cw = { 36, w * 0.50f - 60, w * 0.18f - 10, w * 0.12f - 6, w * 0.20f - 6 };
        var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        var left = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        using var bold = new Font(Font, FontStyle.Bold);

        string[] heads = { "#", "Name", "Score", "Level", "Date" };
        using (var hb = new SolidBrush(_p.Muted))
            for (int c = 0; c < 5; c++)
                g.DrawString(heads[c], bold, hb, new RectangleF(4 + cx[c], 0, cw[c], HeaderH), c is 2 or 3 ? right : left);

        for (int i = 0; i < _list.Count; i++)
        {
            var en = _list[i];
            bool hl = _highlight != null && en == _highlight;
            float y = HeaderH + i * (SlabH + Depth + Gap);
            var top = Block3D.Draw(g, new RectangleF(4, y, w, SlabH), Depth, 8f, hl ? _p.Accent : _p.Tile, hl ? Block3D.Mix(_p.Accent, Color.Black, 0.4f) : _p.Edge);
            var ink = hl ? Color.White : _p.Ink;
            using var ib = new SolidBrush(ink);
            var f = hl ? bold : Font;

            // rank: a coin for the podium, plain number otherwise
            if (i < 3)
            {
                Color[] medal = { Color.FromArgb(241, 196, 15), Color.FromArgb(189, 195, 199), Color.FromArgb(205, 127, 50) };
                var coin = new RectangleF(top.X + 8, top.Y + 3, 22, 22);
                using (var cs = new SolidBrush(Block3D.Mix(medal[i], Color.Black, 0.45f))) g.FillEllipse(cs, coin.X, coin.Y + 2, coin.Width, coin.Height);
                using (var cb = new LinearGradientBrush(coin, Block3D.Mix(medal[i], Color.White, 0.5f), medal[i], 60f)) g.FillEllipse(cb, coin);
                using var cf = new Font("Segoe UI", 9f, FontStyle.Bold);
                using var cfmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var ct = new SolidBrush(Color.FromArgb(60, 40, 10));
                g.DrawString((i + 1).ToString(), cf, ct, coin, cfmt);
            }
            else g.DrawString((i + 1).ToString(), f, ib, new RectangleF(top.X + cx[0] - 4 + 8, top.Y, cw[0], top.Height), left);

            g.DrawString(en.Name, f, ib, new RectangleF(top.X + cx[1] - 4, top.Y, cw[1], top.Height), left);
            g.DrawString(en.Score.ToString(), f, ib, new RectangleF(top.X + cx[2] - 4, top.Y, cw[2], top.Height), right);
            g.DrawString(en.Level.ToString(), f, ib, new RectangleF(top.X + cx[3] - 4, top.Y, cw[3], top.Height), right);
            g.DrawString(en.Date.ToString("d MMM yy"), f, ib, new RectangleF(top.X + cx[4] - 4, top.Y, cw[4], top.Height), left);
        }
        right.Dispose(); left.Dispose();
    }
}

/// <summary>Shows the combo multiplier on a raised slab, with a bar that drains as the combo window runs out.</summary>
internal sealed class ComboMeter : Control
{
    private int _mult = 1;
    private float _fraction;
    private readonly System.Diagnostics.Stopwatch _bump = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private const float BumpSeconds = 0.4f;

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SlabColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color TrackColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color InkColor { get; set; } = Color.Black;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color MutedColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color[] TierColors { get; set; } = { Color.Gray };

    public ComboMeter()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _timer.Tick += (_, _) => { if (_bump.Elapsed.TotalSeconds >= BumpSeconds) { _bump.Reset(); _timer.Stop(); } Invalidate(); };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }

    private Color Tier => TierColors[Math.Clamp(_mult - 1, 0, TierColors.Length - 1)];

    /// <summary>Updates the shown multiplier and how much of the combo window is left (0..1).</summary>
    public void SetState(int multiplier, float fraction)
    {
        fraction = Math.Clamp(fraction, 0f, 1f);
        if (multiplier == _mult && Math.Abs(fraction - _fraction) < 0.004f) return;
        _mult = multiplier; _fraction = fraction;
        Invalidate();
    }

    /// <summary>Makes the multiplier slab pop, used when the combo grows.</summary>
    public void Bump() { _bump.Restart(); _timer.Start(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        bool active = _mult > 1;
        float depth = 5f, slabW = 116f, slabH = Math.Max(14f, Height - depth - 8f);
        float bump = _bump.IsRunning ? (float)Math.Sin(Math.PI * Math.Min(1.0, _bump.Elapsed.TotalSeconds / BumpSeconds)) : 0f;
        var face = new RectangleF(2, 2 + 2, slabW, slabH);

        var state = g.Save();
        float cx = face.X + face.Width / 2f, cy = face.Y + face.Height / 2f, sc = 1f + 0.35f * bump;
        g.TranslateTransform(cx, cy); g.ScaleTransform(sc, sc); g.TranslateTransform(-cx, -cy);
        var top = Block3D.Draw(g, face, depth, 8f, active ? Tier : SlabColor, active ? Block3D.Mix(Tier, Color.Black, 0.45f) : SideColor);
        using (var f = new Font("Segoe UI", 11f, FontStyle.Bold))
        using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            using var sh = new SolidBrush(Color.FromArgb(50, 0, 0, 0));
            using var ink = new SolidBrush(active ? Color.White : MutedColor);
            string text = "COMBO ×" + _mult;
            g.DrawString(text, f, sh, new RectangleF(top.X + 1, top.Y + 1.5f, top.Width, top.Height), fmt);
            g.DrawString(text, f, ink, top, fmt);
        }
        g.Restore(state);

        // draining window bar
        var bar = new RectangleF(slabW + 16, Height / 2f - 6f, Math.Max(10, Width - slabW - 20), 12f);
        using (var tp = Block3D.Rounded(bar, 6f))
        using (var tb = new LinearGradientBrush(bar, Block3D.Mix(TrackColor, Color.Black, 0.35f), Block3D.Mix(TrackColor, Color.White, 0.05f), 90f))
            g.FillPath(tb, tp);
        if (active && _fraction > 0f)
        {
            var fill = new RectangleF(bar.X, bar.Y, Math.Max(12f, bar.Width * _fraction), bar.Height);
            using var fp = Block3D.Rounded(fill, 6f);
            using var fb = new LinearGradientBrush(fill, Block3D.Mix(Tier, Color.White, 0.35f), Block3D.Mix(Tier, Color.Black, 0.18f), 90f);
            g.FillPath(fb, fp);
        }
    }
}

/// <summary>The four power-up keys: raised blocks with an icon, a count badge and a shortcut number.</summary>
internal sealed class PowerBar : Control
{
    public event Action<int>? Activated;

    public static readonly string[] Names = { "Freeze", "+15 seconds", "Reveal a word", "Double points" };
    public static readonly string[] Blurbs =
    {
        "stops the clock and your combo for 8 seconds",
        "adds 15 seconds to the clock",
        "finds one word for you",
        "your next 3 words score double",
    };
    private static readonly Color[] Tints =
    {
        Color.FromArgb(70, 170, 235), Color.FromArgb(60, 180, 110), Color.FromArgb(170, 110, 230), Color.FromArgb(240, 180, 30),
    };

    private const float Face = 44f, Gap = 8f, Depth = 5f;
    private readonly int[] _counts = new int[4];
    private readonly System.Diagnostics.Stopwatch[] _bump = { new(), new(), new(), new() };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };
    private readonly ToolTip _tip = new();
    private bool _enabled = true, _freezeOn, _doubleOn;
    private int _hot = -1, _down = -1;
    private const float BumpSeconds = 0.45f;

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SlabColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color InkColor { get; set; } = Color.Black;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color MutedColor { get; set; } = Color.Gray;

    public PowerBar()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _timer.Tick += (_, _) =>
        {
            bool busy = false;
            foreach (var b in _bump) { if (b.IsRunning) { if (b.Elapsed.TotalSeconds >= BumpSeconds) b.Reset(); else busy = true; } }
            if (!busy) _timer.Stop();
            Invalidate();
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _timer.Dispose(); _tip.Dispose(); }
        base.Dispose(disposing);
    }

    public void SetState(int[] counts, bool enabled, bool freezeOn, bool doubleOn)
    {
        bool changed = enabled != _enabled || freezeOn != _freezeOn || doubleOn != _doubleOn;
        for (int i = 0; i < 4; i++) if (_counts[i] != counts[i]) { _counts[i] = counts[i]; changed = true; }
        _enabled = enabled; _freezeOn = freezeOn; _doubleOn = doubleOn;
        if (changed) Invalidate();
    }

    public void Bump(int index) { _bump[index].Restart(); _timer.Start(); }

    private RectangleF SlotRect(int i)
    {
        float total = 4 * Face + 3 * Gap;
        float x = Width - total - 4 + i * (Face + Gap);
        return new RectangleF(x, 3, Face, Math.Max(20f, Height - Depth - 11f));
    }

    private int HitTest(Point p)
    {
        for (int i = 0; i < 4; i++)
        {
            var r = SlotRect(i);
            if (new RectangleF(r.X, r.Y, r.Width, r.Height + Depth + 4).Contains(p)) return i;
        }
        return -1;
    }

    private bool CanUse(int i) => _enabled && _counts[i] > 0 && !(i == 0 && _freezeOn) && !(i == 3 && _doubleOn);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int h = HitTest(e.Location);
        if (h == _hot) return;
        _hot = h;
        Cursor = h >= 0 && CanUse(h) ? Cursors.Hand : Cursors.Default;
        if (h >= 0) _tip.SetToolTip(this, $"{Names[h]} ({h + 1}) — {Blurbs[h]}. You have {_counts[h]}.");
        else _tip.SetToolTip(this, null);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { _hot = -1; _down = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = HitTest(e.Location); Invalidate(); } base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        int d = _down; _down = -1; Invalidate();
        base.OnMouseUp(e);
        if (d >= 0 && d == HitTest(e.Location) && CanUse(d)) Activated?.Invoke(d);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var small = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (int i = 0; i < 4; i++)
        {
            var r = SlotRect(i);
            bool usable = CanUse(i), has = _counts[i] > 0;
            bool active = (i == 0 && _freezeOn) || (i == 3 && _doubleOn);
            float bump = _bump[i].IsRunning ? (float)Math.Sin(Math.PI * Math.Min(1.0, _bump[i].Elapsed.TotalSeconds / BumpSeconds)) : 0f;
            var tint = Tints[i];

            var state = g.Save();
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, sc = 1f + 0.3f * bump;
            g.TranslateTransform(cx, cy); g.ScaleTransform(sc, sc); g.TranslateTransform(-cx, -cy);

            var topColor = active ? Block3D.Mix(SlabColor, tint, 0.65f) : has ? SlabColor : Block3D.Mix(SlabColor, BackColor, 0.5f);
            bool sunk = !usable && !active;
            var top = Block3D.Draw(g, r, Depth, 9f, topColor, SideColor, usable && _hot == i && _down != i ? 2f : 0f,
                                   _down == i && usable ? Depth * 0.85f : sunk ? Depth * 0.6f : 0f, shadow: !sunk);
            DrawIcon(g, i, top, has || active ? tint : MutedColor);

            // count badge and shortcut number
            var badge = new RectangleF(top.Right - 13, top.Y - 7, 18, 18);
            using (var bb = new SolidBrush(has ? tint : SideColor)) g.FillEllipse(bb, badge);
            using (var bt = new SolidBrush(has ? Color.White : MutedColor)) g.DrawString(_counts[i].ToString(), small, bt, badge, fmt);
            using (var kb = new SolidBrush(MutedColor)) g.DrawString((i + 1).ToString(), small, kb, new RectangleF(top.X + 1, top.Bottom - 14, 12, 12), fmt);
            g.Restore(state);
        }
    }

    internal static void DrawIcon(Graphics g, int kind, RectangleF r, Color c)
    {
        float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f, u = Math.Min(r.Width, r.Height) * 0.30f;
        using var pen = new Pen(c, 2.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        switch (kind)
        {
            case 0: // snowflake
                for (int k = 0; k < 3; k++)
                {
                    double a = Math.PI / 3 * k;
                    float dx = (float)Math.Cos(a) * u, dy = (float)Math.Sin(a) * u;
                    g.DrawLine(pen, cx - dx, cy - dy, cx + dx, cy + dy);
                }
                for (int k = 0; k < 6; k++)
                {
                    double a = Math.PI / 3 * k;
                    float ex = cx + (float)Math.Cos(a) * u * 0.7f, ey = cy + (float)Math.Sin(a) * u * 0.7f;
                    float nx = (float)Math.Cos(a + 0.9) * u * 0.3f, ny = (float)Math.Sin(a + 0.9) * u * 0.3f;
                    float mx = (float)Math.Cos(a - 0.9) * u * 0.3f, my = (float)Math.Sin(a - 0.9) * u * 0.3f;
                    g.DrawLine(pen, ex, ey, ex + nx, ey + ny);
                    g.DrawLine(pen, ex, ey, ex + mx, ey + my);
                }
                break;
            case 1: // clock
                g.DrawEllipse(pen, cx - u, cy - u, u * 2, u * 2);
                g.DrawLine(pen, cx, cy, cx, cy - u * 0.65f);
                g.DrawLine(pen, cx, cy, cx + u * 0.5f, cy + u * 0.2f);
                break;
            case 2: // magnifying glass
                g.DrawEllipse(pen, cx - u * 0.95f, cy - u * 0.95f, u * 1.4f, u * 1.4f);
                g.DrawLine(pen, cx + u * 0.2f, cy + u * 0.2f, cx + u * 0.95f, cy + u * 0.95f);
                break;
            default: // x2
                using (var f = new Font("Segoe UI", u * 1.25f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var b = new SolidBrush(c))
                using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("×2", f, b, new RectangleF(r.X, r.Y - 1, r.Width, r.Height), fmt);
                break;
        }
    }
}

/// <summary>The daily challenge summary: today's card, streak and best score, and the last seven days as slabs.</summary>
internal sealed class DailyPanel : Control
{
    private readonly Palette _p;
    private readonly DateTime _today;
    private readonly IReadOnlyList<DailyResult> _results;
    private readonly DailyResult? _todays;
    private readonly bool _inProgress;

    public DailyPanel(Palette p, DateTime today, IReadOnlyList<DailyResult> results, bool inProgress)
    {
        _p = p; _today = today.Date; _results = results; _inProgress = inProgress;
        _todays = results.FirstOrDefault(r => r.Date == _today);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = p.Bg;
        Font = new Font("Segoe UI", 10f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        float w = Width - 8f;
        using var title = new Font("Segoe UI", 13f, FontStyle.Bold);
        using var big = new Font("Segoe UI", 22f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 9f);
        using var smallBold = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var ink = new SolidBrush(_p.Ink);
        using var muted = new SolidBrush(_p.Muted);
        using var white = new SolidBrush(Color.White);
        using var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        // today's card
        bool played = _todays != null;
        var topCol = played ? Block3D.Mix(_p.Tile, _p.Accent, 0.18f) : _p.Tile;
        var card = Block3D.Draw(g, new RectangleF(4, 6, w, 112), 8f, 14f, topCol, _p.Edge);
        g.DrawString(_today.ToString("dddd, d MMMM"), title, ink, card.X + 16, card.Y + 10);
        if (played)
        {
            g.DrawString($"{_todays!.Score}", big, new SolidBrush(_p.Accent), card.X + 16, card.Y + 36);
            g.DrawString($"points  ·  {_todays.Words} of {_todays.Total} words" + (_todays.FullWord ? "  ·  full word found" : ""), small, muted, card.X + 16, card.Y + 78);
        }
        else
        {
            g.DrawString(_inProgress ? "Today's challenge is in progress." : "Today's puzzle is ready.", smallBold, ink, card.X + 16, card.Y + 42);
            g.DrawString("7 letters, 3:00 on the clock. Find as many words as you can —\nthe same letters for everyone today. Power-ups are off.", small, muted, card.X + 16, card.Y + 62);
        }

        // streak and best
        int streak = DailyStore.Streak(_today, _results);
        int best = _results.Count == 0 ? 0 : _results.Max(r => r.Score);
        float half = (w - 12) / 2f;
        for (int i = 0; i < 2; i++)
        {
            var r = new RectangleF(4 + i * (half + 12), 146, half, 46);
            var t = Block3D.Draw(g, r, 6f, 10f, _p.Tile, _p.Edge);
            string label = i == 0 ? "Streak" : "Best score";
            string value = i == 0 ? $"{streak} day{(streak == 1 ? "" : "s")}" : best.ToString();
            g.DrawString(label, small, muted, t.X + 12, t.Y + 4);
            g.DrawString(value, smallBold, ink, new RectangleF(t.X, t.Y + 3, t.Width - 12, t.Height), new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center });
        }

        // last seven days
        g.DrawString("Last 7 days", smallBold, muted, 6, 214);
        float gap = 8f, cw = (w - 6 * gap) / 7f;
        for (int i = 0; i < 7; i++)
        {
            var day = _today.AddDays(i - 6);
            var res = _results.FirstOrDefault(r => r.Date == day);
            bool isToday = day == _today;
            var r = new RectangleF(4 + i * (cw + gap), 238, cw, 66);
            var top = Block3D.Draw(g, r, 6f, 9f, res != null ? Block3D.Mix(_p.Tile, _p.Accent, 0.55f) : Block3D.Mix(_p.Tile, _p.Bg, 0.5f), _p.Edge,
                                   0f, res != null ? 0f : 4f, shadow: res != null);
            if (isToday) { using var path = Block3D.Rounded(top, 9f); using var pen = new Pen(_p.Accent, 2.5f); g.DrawPath(pen, path); }
            var fore = res != null ? white : muted;
            g.DrawString(day.ToString("ddd"), small, fore, new RectangleF(top.X, top.Y + 6, top.Width, 16), centre);
            g.DrawString(res != null ? res.Score.ToString() : "–", smallBold, fore, new RectangleF(top.X, top.Y + 26, top.Width, top.Height - 28), centre);
        }
    }
}

/// <summary>An on/off switch: a groove with a raised knob that slides across.</summary>
internal sealed class Switch3D : Control
{
    public event EventHandler? CheckedChanged;
    private bool _checked;
    private float _pos; // 0 = off, 1 = on
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 15 };

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color OnColor { get; set; } = Color.Orange;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color OffColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color KnobColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color KnobSideColor { get; set; } = Color.Gray;

    [Hidden(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set { if (_checked == value) return; _checked = value; _timer.Start(); CheckedChanged?.Invoke(this, EventArgs.Empty); }
    }

    public Switch3D()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(76, 44);
        Cursor = Cursors.Hand;
        _timer.Tick += (_, _) =>
        {
            float target = _checked ? 1f : 0f;
            _pos += (target - _pos) * 0.35f;
            if (Math.Abs(target - _pos) < 0.01f) { _pos = target; _timer.Stop(); }
            Invalidate();
        };
    }

    public void SetCheckedSilently(bool value) { _checked = value; _pos = value ? 1f : 0f; Invalidate(); }

    protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var groove = new RectangleF(2, 8, Width - 5, 24);
        using (var gp = Block3D.Rounded(groove, 12f))
        using (var gb = new LinearGradientBrush(groove, Block3D.Mix(Block3D.Mix(OffColor, OnColor, _pos), Color.Black, 0.3f), Block3D.Mix(Block3D.Mix(OffColor, OnColor, _pos), Color.White, 0.05f), 90f))
            g.FillPath(gb, gp);
        float knob = 24f, x = 4 + _pos * (Width - 9 - knob);
        Block3D.Draw(g, new RectangleF(x, 5, knob, knob - 2), 5f, 9f, KnobColor, KnobSideColor);
    }
}

/// <summary>A row of exclusive options drawn as keys; the chosen one is pressed in.</summary>
internal sealed class Segmented3D : Control
{
    public event EventHandler? SelectedChanged;
    private readonly string[] _options;
    private int _selected, _hot = -1;

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color TopColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color SideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color InkColor { get; set; } = Color.Black;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color AccentColor { get; set; } = Color.Orange;

    [Hidden(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selected;
        set { if (_selected == value) return; _selected = value; Invalidate(); SelectedChanged?.Invoke(this, EventArgs.Empty); }
    }

    public void SetSelectedSilently(int index) { _selected = index; Invalidate(); }

    public Segmented3D(params string[] options)
    {
        _options = options;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(options.Length * 88 + 4, 48);
        Cursor = Cursors.Hand;
    }

    private RectangleF Slot(int i) => new(2 + i * 88, 3, 84, 32);
    private int Hit(Point p) { for (int i = 0; i < _options.Length; i++) if (new RectangleF(Slot(i).X, Slot(i).Y, 84, 44).Contains(p)) return i; return -1; }

    protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Location); if (h != _hot) { _hot = h; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { _hot = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseUp(MouseEventArgs e) { int h = Hit(e.Location); if (h >= 0 && e.Button == MouseButtons.Left) SelectedIndex = h; base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var f = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < _options.Length; i++)
        {
            bool sel = i == _selected;
            var top = Block3D.Draw(g, Slot(i), 5f, 8f, sel ? AccentColor : TopColor, sel ? Block3D.Mix(AccentColor, Color.Black, 0.4f) : SideColor,
                                   !sel && _hot == i ? 2f : 0f, sel ? 4.2f : 0f, shadow: !sel);
            using var b = new SolidBrush(sel ? Color.White : InkColor);
            g.DrawString(_options[i], f, b, top, fmt);
        }
    }
}

/// <summary>A horizontal slider: a groove that fills with colour and a raised knob you drag.</summary>
internal sealed class Slider3D : Control
{
    public event EventHandler? ValueChanged;
    public event EventHandler? Released; // the mouse was let go after a drag or click
    private int _value;
    private bool _drag;

    [Hidden(DesignerSerializationVisibility.Hidden)] public Color FillColor { get; set; } = Color.Orange;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color GrooveColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color KnobColor { get; set; } = Color.White;
    [Hidden(DesignerSerializationVisibility.Hidden)] public Color KnobSideColor { get; set; } = Color.Gray;
    [Hidden(DesignerSerializationVisibility.Hidden)] public bool Dimmed { get; set; }

    [Hidden(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set { value = Math.Clamp(value, 0, 100); if (_value == value) return; _value = value; Invalidate(); ValueChanged?.Invoke(this, EventArgs.Empty); }
    }

    public Slider3D()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Size = new Size(150, 44);
        Cursor = Cursors.Hand;
    }

    public void SetValueSilently(int v) { _value = Math.Clamp(v, 0, 100); Invalidate(); }

    private const float Pad = 12f;
    private float TrackWidth => Width - 2 * Pad;
    private void SetFromX(int x) => Value = (int)Math.Round((x - Pad) / TrackWidth * 100f);

    protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _drag = true; Capture = true; SetFromX(e.X); } base.OnMouseDown(e); }
    protected override void OnMouseMove(MouseEventArgs e) { if (_drag) SetFromX(e.X); base.OnMouseMove(e); }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_drag) { _drag = false; Capture = false; Released?.Invoke(this, EventArgs.Empty); }
        base.OnMouseUp(e);
    }
    protected override void OnMouseWheel(MouseEventArgs e) { Value += Math.Sign(e.Delta) * 10; Released?.Invoke(this, EventArgs.Empty); base.OnMouseWheel(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cy = Height / 2f - 2, kx = Pad + TrackWidth * _value / 100f;
        var groove = new RectangleF(Pad - 4, cy - 5, TrackWidth + 8, 10);
        Color fill = Dimmed ? Block3D.Mix(FillColor, GrooveColor, 0.65f) : FillColor;
        using (var gp = Block3D.Rounded(groove, 5f))
        using (var gb = new LinearGradientBrush(groove, Block3D.Mix(GrooveColor, Color.Black, 0.35f), Block3D.Mix(GrooveColor, Color.White, 0.05f), 90f))
            g.FillPath(gb, gp);
        var filled = new RectangleF(groove.X, groove.Y, Math.Max(10f, kx - groove.X), groove.Height);
        using (var fp = Block3D.Rounded(filled, 5f))
        using (var fb = new LinearGradientBrush(filled, Block3D.Mix(fill, Color.White, 0.35f), Block3D.Mix(fill, Color.Black, 0.18f), 90f))
            g.FillPath(fb, fp);
        Block3D.Draw(g, new RectangleF(kx - 9, cy - 11, 18, 20), 4f, 6f, KnobColor, KnobSideColor, _drag ? 0f : 0f, _drag ? 2f : 0f);
    }
}
