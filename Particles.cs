using System.Diagnostics;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>
/// A small particle engine for celebrations: confetti chips that tumble in 3-D (their width squashes as they spin)
/// and round sparks that glow, all pulled down by gravity and fading out.
/// </summary>
internal sealed class ParticleSystem
{
    private struct Particle
    {
        public float X, Y, VX, VY, Life, MaxLife, Size, Rot, Spin, Phase, PhaseSpeed;
        public Color Color;
        public bool Spark;
    }

    private readonly List<Particle> _items = new();
    private readonly Random _rng = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastTicks;

    public float Gravity { get; set; } = 1100f;
    public bool Active => _items.Count > 0;

    /// <summary>Throws <paramref name="count"/> particles out of a point.</summary>
    public void Burst(float x, float y, int count, IReadOnlyList<Color> palette, float power = 1f)
    {
        if (!Active) _lastTicks = _clock.ElapsedTicks;
        for (int i = 0; i < count; i++)
        {
            double angle = _rng.NextDouble() * Math.PI * 2;
            float speed = (90f + (float)_rng.NextDouble() * 190f) * power;
            float life = 0.8f + (float)_rng.NextDouble() * 0.7f;
            _items.Add(new Particle
            {
                X = x, Y = y,
                VX = (float)Math.Cos(angle) * speed,
                VY = (float)Math.Sin(angle) * speed - 40f * power,
                Life = life, MaxLife = life,
                Size = 4f + (float)_rng.NextDouble() * 5f,
                Rot = (float)(_rng.NextDouble() * 360), Spin = (float)(_rng.NextDouble() - 0.5) * 720f,
                Phase = (float)(_rng.NextDouble() * Math.PI * 2), PhaseSpeed = 8f + (float)_rng.NextDouble() * 10f,
                Color = palette[_rng.Next(palette.Count)],
                Spark = _rng.NextDouble() < 0.3,
            });
        }
    }

    /// <summary>Advances by the real time since the last call; returns true while particles remain.</summary>
    public bool Update()
    {
        long now = _clock.ElapsedTicks;
        float dt = Math.Min(0.05f, (float)(now - _lastTicks) / Stopwatch.Frequency);
        _lastTicks = now;
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            var p = _items[i];
            p.Life -= dt;
            if (p.Life <= 0) { _items.RemoveAt(i); continue; }
            float drag = Math.Max(0f, 1f - 1.6f * dt);
            p.VX *= drag; p.VY = p.VY * drag + Gravity * dt;
            p.X += p.VX * dt; p.Y += p.VY * dt;
            p.Rot += p.Spin * dt; p.Phase += p.PhaseSpeed * dt;
            _items[i] = p;
        }
        return Active;
    }

    public void Draw(Graphics g)
    {
        if (_items.Count == 0) return;
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        foreach (var p in _items)
        {
            float fade = Math.Min(1f, p.Life / 0.35f);
            if (p.Spark)
            {
                float r = p.Size * 0.55f * (0.6f + 0.4f * p.Life / p.MaxLife);
                using var glow = new SolidBrush(Color.FromArgb((int)(60 * fade), p.Color));
                using var core = new SolidBrush(Color.FromArgb((int)(255 * fade), Block3D.Mix(p.Color, Color.White, 0.6f)));
                g.FillEllipse(glow, p.X - r * 2, p.Y - r * 2, r * 4, r * 4);
                g.FillEllipse(core, p.X - r, p.Y - r, r * 2, r * 2);
                continue;
            }

            // confetti chip: spins around its centre and tumbles; width follows the tumble so it reads as 3-D
            float face = (float)Math.Cos(p.Phase);
            float w = Math.Max(0.8f, Math.Abs(face) * p.Size * 1.6f), h = p.Size;
            var shade = Block3D.Mix(p.Color, face > 0 ? Color.White : Color.Black, 0.18f * Math.Abs(face) + 0.05f);
            var state = g.Save();
            g.TranslateTransform(p.X, p.Y);
            g.RotateTransform(p.Rot);
            using (var b = new SolidBrush(Color.FromArgb((int)(255 * fade), shade)))
                g.FillRectangle(b, -w / 2, -h / 2, w, h);
            g.Restore(state);
        }
        g.SmoothingMode = smoothing;
    }
}
