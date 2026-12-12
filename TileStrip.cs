using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>
/// A row of chunky 3-D letter blocks drawn with GDI+: an extruded side, a lit top face, a soft ground
/// shadow, hover lift, press-down, a Y-axis flip when shuffled and a pop-in when a block appears.
/// </summary>
internal sealed class TileStrip : Control
{
    public event Action<int>? TileClicked;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Interactive { get; set; }
    /// <summary>Largest block edge in pixels; shrinks automatically to fit the width.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int MaxTile { get; set; } = 64;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Placeholder { get; set; } = "";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color TopColor { get; set; } = Color.White;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color SideColor { get; set; } = Color.Gray;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color InkColor { get; set; } = Color.Black;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color MutedColor { get; set; } = Color.Gray;

    private char[] _letters = Array.Empty<char>();
    private bool[] _used = Array.Empty<bool>();
    private float[] _hover = Array.Empty<float>(), _press = Array.Empty<float>(), _pop = Array.Empty<float>();
    private int _hot = -1, _down = -1;
    private readonly Stopwatch _spin = new();
    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 15 };
    private const float FlipSeconds = 0.45f, FlipStagger = 0.06f, CelStagger = 0.07f;
    private readonly Stopwatch _cel = new();
    private readonly ParticleSystem _particles = new();
    private bool[] _celBurst = Array.Empty<bool>();
    private char[] _celLetters = Array.Empty<char>();
    private Color _celTint;
    private bool _celBig;
    private (char[] Letters, bool[] Used)? _pending; // latest items requested while a celebration plays

    public TileStrip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        TabStop = false;
        _anim.Tick += (_, _) => Step();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _anim.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Sets the blocks. Newly added ones pop in; existing ones keep their animation state.</summary>
    public void SetItems(char[] letters, Func<int, bool> isUsed)
    {
        var used = new bool[letters.Length];
        for (int i = 0; i < used.Length; i++) used[i] = isUsed(i);
        if (_cel.IsRunning)
        {
            // the word was just cleared after being accepted: keep celebrating, show the cleared state afterwards.
            // The player typing a new letter cuts the celebration short.
            if (letters.Length == 0) { _pending = ((char[])letters.Clone(), used); return; }
            _cel.Reset(); _pending = null;
        }
        int old = _letters.Length;
        _letters = (char[])letters.Clone();
        Array.Resize(ref _used, letters.Length);
        Array.Resize(ref _hover, letters.Length);
        Array.Resize(ref _press, letters.Length);
        Array.Resize(ref _pop, letters.Length);
        for (int i = 0; i < letters.Length; i++)
        {
            _used[i] = used[i];
            if (i >= old) _pop[i] = 0f; else if (_pop[i] == 0f && !Interactive) { /* keep */ }
            if (i < old && _pop[i] == 0f && old > 0) _pop[i] = 1f;
        }
        if (_hot >= _letters.Length) _hot = -1;
        Kick();
    }

    /// <summary>Flips every block around its vertical axis, left to right.</summary>
    public void Spin() { _spin.Restart(); Kick(); }

    /// <summary>Plays a hop-and-flip celebration of the given word; blocks turn to <paramref name="tint"/>.</summary>
    public void Celebrate(char[] letters, Color tint, bool big = false)
    {
        if (letters.Length == 0) return;
        _celLetters = (char[])letters.Clone(); _celTint = tint; _celBig = big; _pending = null;
        _celBurst = new bool[letters.Length];
        _cel.Restart();
        Kick();
    }

    private float CelDuration => _celBig ? 0.8f : 0.6f;
    private float CelTotal => CelDuration + CelStagger * _celLetters.Length + 0.25f;

    private void Kick() { if (!_anim.Enabled) _anim.Start(); Invalidate(); }

    private float SpinTotal => FlipSeconds + FlipStagger * _letters.Length;

    private void Step()
    {
        bool busy = false;
        for (int i = 0; i < _letters.Length; i++)
        {
            float hoverT = Interactive && i == _hot && !_used[i] ? 1f : 0f;
            float pressT = (_used[i] && Interactive) || (_down == i && i == _hot) ? 1f : 0f;
            _hover[i] = Approach(_hover[i], hoverT, 0.18f, ref busy);
            _press[i] = Approach(_press[i], pressT, 0.35f, ref busy);
            _pop[i] = Approach(_pop[i], 1f, 0.14f, ref busy);
        }
        if (_spin.IsRunning)
        {
            if (_spin.Elapsed.TotalSeconds >= SpinTotal) _spin.Reset(); else busy = true;
        }
        if (_cel.IsRunning)
        {
            // each block throws a burst when it reaches the top of its hop
            var cells = Cells(_celLetters.Length);
            float s = Size_(_celLetters.Length);
            double t = _cel.Elapsed.TotalSeconds;
            for (int i = 0; i < _celLetters.Length; i++)
            {
                if (_celBurst[i] || (t - i * CelStagger) / CelDuration < 0.45) continue;
                _celBurst[i] = true;
                var pal = new[] { _celTint, TopColor, Color.White, Color.FromArgb(255, 215, 64), Block3D.Mix(_celTint, Color.White, 0.4f) };
                if (Prefs.Particles) _particles.Burst(cells[i].X + s / 2f, cells[i].Y + s * 0.4f, _celBig ? 26 : 14, pal, _celBig ? 1.2f : 1f);
            }
        }
        if (_cel.IsRunning)
        {
            if (_cel.Elapsed.TotalSeconds >= CelTotal)
            {
                _cel.Reset();
                if (_pending is { } pd) { _pending = null; SetItems(pd.Letters, i => pd.Used[i]); }
            }
            else busy = true;
        }
        if (_particles.Active) { _particles.Update(); busy = true; }
        Invalidate();
        if (!busy) _anim.Stop();
    }

    private static float Approach(float v, float target, float speed, ref bool busy)
    {
        if (Math.Abs(v - target) < 0.01f) return target;
        busy = true;
        return v + (target - v) * speed + Math.Sign(target - v) * 0.01f;
    }

    // ---- layout & input --------------------------------------------------

    private float Size_(int n) => Math.Max(16, Math.Min(MaxTile, Math.Min((Width - 12f * (n + 1)) / Math.Max(1, n), Height * 0.78f)));

    private RectangleF[] Cells() => Cells(_letters.Length);

    private RectangleF[] Cells(int n)
    {
        float s = Size_(n), gap = Math.Max(6f, s * 0.2f), depth = s * 0.16f;
        float total = n * s + (n - 1) * gap;
        float x = (Width - total) / 2f, y = (Height - s - depth) / 2f;
        var r = new RectangleF[n];
        for (int i = 0; i < r.Length; i++) r[i] = new RectangleF(x + i * (s + gap), y, s, s + depth);
        return r;
    }

    private int HitTest(Point p)
    {
        var r = Cells();
        for (int i = 0; i < r.Length; i++) if (r[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!Interactive) return;
        int h = HitTest(e.Location);
        if (h != _hot) { _hot = h; Cursor = h >= 0 && !_used[h] ? Cursors.Hand : Cursors.Default; Kick(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hot != -1) { _hot = -1; Kick(); }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (!Interactive || e.Button != MouseButtons.Left) return;
        _down = HitTest(e.Location);
        if (_down >= 0 && _used[_down]) _down = -1;
        Kick();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        int d = _down; _down = -1; Kick();
        if (Interactive && d >= 0 && d == HitTest(e.Location)) TileClicked?.Invoke(d);
    }

    // ---- drawing ---------------------------------------------------------

    private void PaintCelebration(Graphics g)
    {
        int n = _celLetters.Length;
        var cells = Cells(n);
        float s = Size_(n), depth = s * 0.16f, radius = s * 0.2f;
        double t = _cel.Elapsed.TotalSeconds;
        float dur = CelDuration, hopMax = Math.Max(4f, Math.Min(s * (_celBig ? 1.0f : 0.7f), cells[0].Y - 2f)), turns = _celBig ? 2f : 1f;
        using var font = new Font("Segoe UI", s * 0.46f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (int i = 0; i < n; i++)
        {
            var c = cells[i];
            float p = (float)Math.Clamp((t - i * CelStagger) / dur, 0, 1);
            float hop = (float)Math.Sin(Math.PI * p) * hopMax;
            float sx = Math.Max(0.03f, Math.Abs((float)Math.Cos(Math.PI * turns * p)));
            float tint = Math.Min(1f, p * 5f) * 0.9f;
            float cx = c.X + s / 2f, cy = c.Y + (s + depth) / 2f;

            // shadow stays on the ground and shrinks as the block rises
            float k = 1f - 0.45f * hop / hopMax;
            using (var sh = new SolidBrush(Color.FromArgb((int)(70 * k), 0, 0, 0)))
                g.FillEllipse(sh, cx - s * 0.42f * k, c.Y + depth + s - s * 0.06f, s * 0.84f * k, s * 0.2f * k);

            var state = g.Save();
            g.TranslateTransform(cx, cy - hop);
            g.ScaleTransform(sx, 1f);
            g.TranslateTransform(-cx, -cy);
            var top = Block3D.Draw(g, new RectangleF(c.X, c.Y, s, s), depth, radius, Block3D.Mix(TopColor, _celTint, tint), SideColor, shadow: false);
            string ch = char.ToUpperInvariant(_celLetters[i]).ToString();
            using (var shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
                g.DrawString(ch, font, shadow, new RectangleF(top.X + 1.5f, top.Y + 2.5f, top.Width, top.Height), fmt);
            using (var ink = new SolidBrush(InkColor))
                g.DrawString(ch, font, ink, top, fmt);
            g.Restore(state);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        PaintTiles(e.Graphics);
        _particles.Draw(e.Graphics);
    }

    private void PaintTiles(Graphics g)
    {
        g.Clear(BackColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

        if (_cel.IsRunning) { PaintCelebration(g); return; }

        if (_letters.Length == 0)
        {
            if (Placeholder.Length > 0)
                TextRenderer.DrawText(g, Placeholder, Font, ClientRectangle, MutedColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        var cells = Cells();
        float s = Size_(_letters.Length), depth = s * 0.16f, radius = s * 0.2f;
        double t = _spin.IsRunning ? _spin.Elapsed.TotalSeconds : double.MaxValue;
        using var font = new Font("Segoe UI", s * 0.46f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (int i = 0; i < cells.Length; i++)
        {
            var c = cells[i];
            float cx = c.X + s / 2f, cy = c.Y + (s + depth) / 2f;

            // animation: flip around the vertical axis, and a pop-in scale
            float sx = 1f;
            if (t != double.MaxValue)
            {
                float p = (float)Math.Clamp((t - i * FlipStagger) / FlipSeconds, 0, 1);
                sx = Math.Max(0.03f, Math.Abs((float)Math.Cos(Math.PI * p)));
            }
            float pop = _pop[i], k = pop >= 1f ? 1f : 0.45f + 0.55f * (1f + 2.7f * (float)Math.Pow(pop - 1, 3) + 1.7f * (float)Math.Pow(pop - 1, 2));
            var state = g.Save();
            g.TranslateTransform(cx, cy);
            g.ScaleTransform(sx * k, k);
            g.TranslateTransform(-cx, -cy);

            float lift = _hover[i] * 4f, sink = _press[i] * depth * 0.85f;

            bool used = _used[i] && Interactive;
            var topCol = used ? Block3D.Mix(TopColor, SideColor, 0.55f) : TopColor;
            var top = Block3D.Draw(g, new RectangleF(c.X, c.Y, s, s), depth, radius, topCol, SideColor, lift, sink);

            // letter with a small drop shadow
            string ch = char.ToUpperInvariant(_letters[i]).ToString();
            var tr = new RectangleF(top.X, top.Y - s * 0.02f, top.Width, top.Height);
            using (var shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
                g.DrawString(ch, font, shadow, new RectangleF(tr.X + 1.5f, tr.Y + 2.5f, tr.Width, tr.Height), fmt);
            using (var ink = new SolidBrush(used ? MutedColor : InkColor))
                g.DrawString(ch, font, ink, tr, fmt);

            g.Restore(state);
        }
    }
}
