using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

internal sealed class CreditsView : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;

    private static readonly (string Heading, string[] Lines)[] Sections =
    {
        ("Game", new[] { "Created by Wil Brown" }),
        ("Word lists", new[] { "dwyl/english-words (words_alpha)", "first20hours/google-10000-english (common words)" }),
        ("Built with", new[] { ".NET 10, Windows Forms and GDI+", "Artwork drawn in code, sounds synthesised at runtime" }),
    };

    public CreditsView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public static string Version()
    {
        var v = typeof(CreditsView).Assembly.GetName().Version;
        return v == null ? "" : $"Version {v.Major}.{v.Minor}";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var center = new StringFormat { Alignment = StringAlignment.Center };

        // extruded title
        using (var title = new Font("Segoe UI", 34f, FontStyle.Bold))
        {
            var r = new RectangleF(0, 4, Width, 60);
            using var side = new SolidBrush(Block3D.Mix(p.Accent, Color.Black, 0.45f));
            for (int i = 6; i >= 1; i--) g.DrawString("Letter Mix", title, side, new RectangleF(r.X, r.Y + i, r.Width, r.Height), center);
            using var top = new SolidBrush(p.Accent);
            g.DrawString("Letter Mix", title, top, r, center);
        }
        using var small = new Font("Segoe UI", 9.5f);
        using var mut = new SolidBrush(p.Muted);
        g.DrawString(Version() + "   ·   a word game with 12 levels", small, mut, new RectangleF(0, 74, Width, 22), center);

        using var head = new Font("Segoe UI", 9f, FontStyle.Bold);
        using var line = new Font("Segoe UI", 10.5f);
        using var acc = new SolidBrush(p.Accent);
        using var ink = new SolidBrush(p.Ink);
        float y = 112;
        foreach (var (heading, lines) in Sections)
        {
            float h = 40 + lines.Length * 24;
            var face = Block3D.Draw(g, new RectangleF(4, y, Width - 14, h), 6f, 10f, p.Tile, p.Edge);
            g.DrawString(heading.ToUpperInvariant(), head, acc, face.X + 16, face.Y + 10);
            for (int i = 0; i < lines.Length; i++)
                g.DrawString(lines[i], line, ink, new RectangleF(face.X + 16, face.Y + 32 + i * 24, face.Width - 32, 24));
            y += h + 18;
        }
        using var thanks = new Font("Segoe UI", 11f, FontStyle.Bold);
        g.DrawString("Thanks for playing!", thanks, ink, new RectangleF(0, y + 2, Width, 26), center);
    }
}

internal static class CreditsDialog
{
    public static void Show(IWin32Window owner, Palette p)
    {
        using var f = Dialogs.NewDialog("Credits", new Size(520, 560), p);
        f.Controls.Add(new CreditsView { Theme = p, Location = new Point(16, 12), Size = new Size(488, 460), BackColor = p.Bg });
        var close = Dialogs.NewButton("Close", p, true);
        close.DialogResult = DialogResult.OK;
        close.Location = new Point(520 - close.Width - 16, 484);
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        f.ShowDialog(owner);
    }
}
