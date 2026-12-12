using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>Draws the extruded, lit, shadowed block that every 3-D element in the game is built from.</summary>
internal static class Block3D
{
    public static GraphicsPath Rounded(RectangleF r, float rad)
    {
        float d = Math.Max(0.5f, Math.Min(rad * 2, Math.Min(r.Width, r.Height)));
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Mix(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

    /// <summary>
    /// Draws a block whose resting top face is <paramref name="face"/>. <paramref name="lift"/> raises it,
    /// <paramref name="sink"/> pushes it down into its base. Returns where the top face ended up.
    /// </summary>
    public static RectangleF Draw(Graphics g, RectangleF face, float depth, float radius, Color topColor, Color sideColor,
                                  float lift = 0f, float sink = 0f, bool shadow = true)
    {
        float topY = face.Y - lift + sink;
        float baseY = face.Y + depth;

        if (shadow)
        {
            for (int j = 0; j < 4; j++)
            {
                using var sh = new SolidBrush(Color.FromArgb(18, 0, 0, 0));
                var sr = new RectangleF(face.X + 2 - j, baseY + 5 - j + lift * 0.4f, face.Width + 2 * j, face.Height + 2 * j);
                using var sp = Rounded(sr, radius + j);
                g.FillPath(sh, sp);
            }
        }

        var sideDark = Mix(sideColor, Color.Black, 0.18f);
        for (float y = baseY; y >= topY + 1; y -= 1.5f)
        {
            using var sp = Rounded(new RectangleF(face.X, y, face.Width, face.Height), radius);
            using var sb = new SolidBrush(Mix(sideDark, sideColor, (baseY - y) / Math.Max(1f, depth * 1.2f)));
            g.FillPath(sb, sp);
        }

        var top = new RectangleF(face.X, topY, face.Width, face.Height);
        using (var tp = Rounded(top, radius))
        using (var grad = new LinearGradientBrush(top, Mix(topColor, Color.White, 0.22f), Mix(topColor, Color.Black, 0.10f), 90f))
        using (var rim = new Pen(Color.FromArgb(90, 255, 255, 255), 1.5f))
        {
            g.FillPath(grad, tp);
            g.DrawPath(rim, tp);
        }
        return top;
    }
}
