using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>The "How to play" guide: seven short pages with illustrations, one of them hands-on.</summary>
internal static class Tutorial
{
    public const int Pages = 7;

    private static readonly HashSet<string> PracticeWords = new() { "art", "rat", "tar", "sat", "star", "tsar", "rats", "arts", "tars" };

    public static void Show(IWin32Window owner, Palette p)
    {
        using var f = new TutorialForm();
        Dialogs.Style(f, "How to play", new Size(580, 560), p);
        int page = 0;

        var view = new TutorialView(p) { Location = Point.Empty, Size = new Size(580, 560) };
        f.Controls.Add(view);

        // ---- the hands-on page ----
        var practice = new List<Control>();
        var picked = new List<int>();
        char[] letters = "RATS".ToCharArray();
        var tiles = new TileStrip { Interactive = true, MaxTile = 64, Location = new Point(40, 270), Size = new Size(500, 104) };
        var word = new TileStrip { MaxTile = 46, Placeholder = "Make a word…", Location = new Point(40, 186), Size = new Size(500, 80) };
        var feedback = new Label { Location = new Point(40, 380), Size = new Size(500, 26), TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), ForeColor = p.Muted, Text = "Letters: R, A, T, S" };
        var del = Dialogs.NewButton("Delete", p, false);
        var ok = Dialogs.NewButton("Enter", p, true);
        del.Location = new Point(290 - del.Width - 6, 408);
        ok.Location = new Point(290 + 6, 408);
        foreach (var s in new[] { tiles, word })
        {
            s.BackColor = p.Bg; s.SideColor = p.Edge; s.InkColor = p.Ink; s.MutedColor = p.Muted; s.TopColor = p.Tile;
        }
        word.TopColor = p.Accent; word.InkColor = Color.White;
        practice.AddRange(new Control[] { tiles, word, feedback, del, ok });

        void Refresh()
        {
            tiles.SetItems(letters, i => picked.Contains(i));
            word.SetItems(picked.Select(i => letters[i]).ToArray(), _ => false);
        }
        void Pick(int i) { if (!picked.Contains(i)) { picked.Add(i); Refresh(); } }
        void Delete() { if (picked.Count > 0) { picked.RemoveAt(picked.Count - 1); Refresh(); } }
        void Submit()
        {
            string w = new string(picked.Select(i => letters[i]).ToArray()).ToLowerInvariant();
            if (w.Length == 0) return;
            if (w.Length < 3) { feedback.Text = "Words need at least 3 letters"; feedback.ForeColor = p.Accent; picked.Clear(); Refresh(); return; }
            if (PracticeWords.Contains(w))
            {
                feedback.Text = $"Nice! {w.ToUpperInvariant()} counts. Find another, or press Next."; feedback.ForeColor = Color.FromArgb(47, 143, 91);
                word.Celebrate(w.ToUpperInvariant().ToCharArray(), Color.FromArgb(47, 143, 91), w.Length == 4);
                Sounds.WordFound();
            }
            else { feedback.Text = $"{w.ToUpperInvariant()} isn't one of the practice words — try ART, RAT or STAR"; feedback.ForeColor = p.Accent; }
            picked.Clear();
            Refresh();
        }
        tiles.TileClicked += Pick;
        del.Click += (_, _) => Delete();
        ok.Click += (_, _) => Submit();
        foreach (var c in practice) f.Controls.Add(c);
        Refresh();

        // ---- navigation ----
        var skip = Dialogs.NewButton("Skip", p, false);
        var back = Dialogs.NewButton("Back", p, false);
        var next = Dialogs.NewButton("Next", p, true);
        skip.Location = new Point(14, 490);
        next.Location = new Point(580 - 14 - next.Width, 490);
        back.Location = new Point(next.Left - 8 - back.Width, 490);
        f.Controls.Add(skip); f.Controls.Add(back); f.Controls.Add(next);

        void Go(int target)
        {
            page = Math.Clamp(target, 0, Pages - 1);
            view.Page = page;
            bool onPractice = page == 1;
            foreach (var c in practice) c.Visible = onPractice;
            back.Visible = page > 0;
            skip.Visible = page < Pages - 1;
            next.Text = page == Pages - 1 ? "Let's play" : "Next";
            next.Left = 580 - 14 - next.Width;
            back.Left = next.Left - 8 - back.Width;
            view.Invalidate();
        }
        void Advance() { if (page == Pages - 1) f.DialogResult = DialogResult.OK; else Go(page + 1); }
        next.Click += (_, _) => Advance();
        back.Click += (_, _) => Go(page - 1);
        skip.Click += (_, _) => f.DialogResult = DialogResult.OK;

        f.KeyHandler = key =>
        {
            if (key == Keys.Escape) f.DialogResult = DialogResult.OK;
            else if (key == Keys.Enter) { if (page == 1) Submit(); else Advance(); }
            else if (key == Keys.Right) Go(page + 1);
            else if (key == Keys.Left) Go(page - 1);
            else if (page == 1 && key == Keys.Back) Delete();
            else if (page == 1 && key == Keys.Space)
            {
                picked.Clear();
                var r = new Random(); letters = letters.OrderBy(_ => r.Next()).ToArray();
                Refresh(); tiles.Spin();
            }
            else if (page == 1 && key >= Keys.A && key <= Keys.Z)
            {
                char c = (char)('A' + (key - Keys.A));
                for (int i = 0; i < letters.Length; i++)
                    if (letters[i] == c && !picked.Contains(i)) { Pick(i); break; }
            }
            else return false;
            return true;
        };

        Go(0);
        f.ShowDialog(owner);
    }
}

/// <summary>Paints the title, text and illustration of the current tutorial page.</summary>
internal sealed class TutorialView : Control
{
    private readonly Palette _p;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Page { get; set; }

    public TutorialView(Palette p)
    {
        _p = p;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = p.Bg;
    }

    private static readonly string[] Key1 = { "A–Z", "Enter", "Bksp", "Space" };
    private static readonly string[] Key2 = { "type letters", "submit", "delete", "shuffle" };
    private static readonly Color[] Tiers = { Color.FromArgb(122, 118, 102), Color.FromArgb(47, 143, 91), Color.FromArgb(240, 180, 30), Color.FromArgb(224, 101, 58), Color.FromArgb(226, 70, 110) };
    private static readonly Color[] PowerTints = { Color.FromArgb(70, 170, 235), Color.FromArgb(60, 180, 110), Color.FromArgb(170, 110, 230), Color.FromArgb(240, 180, 30) };

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var title = new Font("Segoe UI", 20f, FontStyle.Bold);
        using var body = new Font("Segoe UI", 11f);
        using var ink = new SolidBrush(_p.Ink);
        using var muted = new SolidBrush(_p.Muted);

        g.DrawString(Tutorial_Title(), title, ink, new RectangleF(30, 22, Width - 60, 40));
        g.DrawString(Tutorial_Body(), body, muted, new RectangleF(30, 68, Width - 60, 96));

        switch (Page)
        {
            case 0: Welcome(g); break;
            case 2: Controls_(g); break;
            case 3: Clock(g); break;
            case 4: Combo(g); break;
            case 5: Powers(g); break;
            case 6: More(g); break;
        }

        // page dots
        for (int i = 0; i < Tutorial.Pages; i++)
        {
            float x = Width / 2f + (i - (Tutorial.Pages - 1) / 2f) * 20f, y = 516;
            bool on = i == Page;
            using var b = new SolidBrush(on ? _p.Accent : _p.Edge);
            g.FillEllipse(b, x - (on ? 6 : 4), y - (on ? 6 : 4), on ? 12 : 8, on ? 12 : 8);
        }
    }

    private string Tutorial_Title() => TitleText[Page];
    private string Tutorial_Body() => BodyText[Page];
    private static readonly string[] TitleText = { "Welcome to Letter Mix", "Give it a try", "Controls", "Beat the clock", "Build a combo", "Power-ups", "There's more" };
    private static readonly string[] BodyText =
    {
        "Make words from the letters on the tiles. Every round hides a word that uses all of them.",
        "Click the tiles to spell a word of 3 or more letters, then press Enter. Try ART, RAT or STAR.",
        "You can play with the mouse or the keyboard.",
        "Each level has a word goal and a time limit. Reach the goal to unlock the next of 12 levels. From level 8 you must also find the full-length word.",
        "Find your next word within 6 seconds to raise the multiplier, up to ×5. Every word is worth more at a higher multiplier.",
        "Use them to get out of a tight spot: click a block or press 1–4. You earn them by clearing levels and by reaching a ×5 combo.",
        "Press Let's play to begin. You can open this guide again any time from Settings or with F1.",
    };

    private void DrawTile(Graphics g, float x, float y, float s, string ch, Color top, Color inkColor)
    {
        var rect = Block3D.Draw(g, new RectangleF(x, y, s, s), s * 0.16f, s * 0.2f, top, _p.Edge);
        using var f = new Font("Segoe UI", s * 0.46f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var sh = new SolidBrush(Color.FromArgb(45, 0, 0, 0));
        using var b = new SolidBrush(inkColor);
        g.DrawString(ch, f, sh, new RectangleF(rect.X + 1.5f, rect.Y + 2.5f, rect.Width, rect.Height), fmt);
        g.DrawString(ch, f, b, rect, fmt);
    }

    private void Slab(Graphics g, RectangleF r, string text, Color top, Color inkColor, bool bold = true, float size = 9.5f)
    {
        var t = Block3D.Draw(g, r, 4f, 7f, top, _p.Edge);
        using var f = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var b = new SolidBrush(inkColor);
        g.DrawString(text, f, b, t, fmt);
    }

    private void Welcome(Graphics g)
    {
        string s = "STAR";
        float size = 64, gap = 14, x0 = (Width - (4 * size + 3 * gap)) / 2f;
        for (int i = 0; i < 4; i++) DrawTile(g, x0 + i * (size + gap), 190, size, s[i].ToString(), _p.Tile, _p.Ink);
        using var f = new Font("Segoe UI", 24f, FontStyle.Bold);
        using var m = new SolidBrush(_p.Muted);
        g.DrawString("↓", f, m, new RectangleF(0, 276, Width, 40), new StringFormat { Alignment = StringAlignment.Center });
        string[] words = { "RAT", "ART", "STAR" };
        float w = 120, h = 28, gp = 14, x = (Width - (3 * w + 2 * gp)) / 2f;
        for (int i = 0; i < 3; i++)
            Slab(g, new RectangleF(x + i * (w + gp), 330, w, h), words[i], i == 2 ? _p.Accent : _p.Tile, i == 2 ? Color.White : _p.Ink);
        using var small = new Font("Segoe UI", 9.5f);
        g.DrawString("STAR uses every letter, so it earns the full-word bonus.", small, m, new RectangleF(0, 376, Width, 24), new StringFormat { Alignment = StringAlignment.Center });
    }

    private void Controls_(Graphics g)
    {
        float w = 104, h = 60, gap = 16, x0 = (Width - (4 * w + 3 * gap)) / 2f;
        using var small = new Font("Segoe UI", 10f);
        using var m = new SolidBrush(_p.Muted);
        for (int i = 0; i < 4; i++)
        {
            var r = new RectangleF(x0 + i * (w + gap), 200, w, h);
            Slab(g, r, Key1[i], i == 1 ? _p.Accent : _p.Tile, i == 1 ? Color.White : _p.Ink, true, 13f);
            g.DrawString(Key2[i], small, m, new RectangleF(r.X - 10, r.Bottom + 18, r.Width + 20, 22), new StringFormat { Alignment = StringAlignment.Center });
        }
        using var body = new Font("Segoe UI", 10.5f);
        g.DrawString("With the mouse, click the tiles in order and use the buttons under them.\nHint costs 1 point. Give up ends the level.", body, m,
                     new RectangleF(60, 340, Width - 120, 70), new StringFormat { Alignment = StringAlignment.Center });
    }

    private void Clock(Graphics g)
    {
        using var bold = new Font("Segoe UI", 12f, FontStyle.Bold);
        using var ink = new SolidBrush(_p.Ink);
        using var m = new SolidBrush(_p.Muted);
        g.DrawString("Time 1:42", bold, ink, 50, 190);
        g.DrawString("Words 7/12", bold, ink, new RectangleF(0, 190, Width, 24), new StringFormat { Alignment = StringAlignment.Center });
        g.DrawString("Score 31", bold, ink, new RectangleF(0, 190, Width - 50, 24), new StringFormat { Alignment = StringAlignment.Far });
        var bar = new RectangleF(50, 224, Width - 100, 14);
        using (var gp = Block3D.Rounded(bar, 7f)) using (var gb = new LinearGradientBrush(bar, Block3D.Mix(_p.Edge, Color.Black, 0.35f), Block3D.Mix(_p.Edge, Color.White, 0.05f), 90f)) g.FillPath(gb, gp);
        var fill = new RectangleF(bar.X, bar.Y, bar.Width * 7 / 12f, bar.Height);
        using (var fp = Block3D.Rounded(fill, 7f)) using (var fb = new LinearGradientBrush(fill, Block3D.Mix(_p.Accent, Color.White, 0.35f), Block3D.Mix(_p.Accent, Color.Black, 0.18f), 90f)) g.FillPath(fb, fp);

        g.DrawString("The 12 levels", bold, m, 50, 268);
        float s = 38, gap = 8, x0 = (Width - (12 * s + 11 * gap)) / 2f;
        for (int i = 0; i < 12; i++)
        {
            bool full = i >= 7;
            Slab(g, new RectangleF(x0 + i * (s + gap), 300, s, 34), (i + 1).ToString(), full ? Block3D.Mix(_p.Tile, _p.Accent, 0.5f) : _p.Tile, full ? Color.White : _p.Ink, true, 9.5f);
        }
        using var small = new Font("Segoe UI", 9.5f);
        g.DrawString("Levels 8–12: find the full-length word as well.", small, m, new RectangleF(0, 362, Width, 22), new StringFormat { Alignment = StringAlignment.Center });
        g.DrawString("Run out of time and you can retry the level.", small, m, new RectangleF(0, 388, Width, 22), new StringFormat { Alignment = StringAlignment.Center });
    }

    private void Combo(Graphics g)
    {
        var tier = Tiers[2];
        var slab = Block3D.Draw(g, new RectangleF(90, 200, 150, 40), 6f, 9f, tier, Block3D.Mix(tier, Color.Black, 0.45f));
        using (var f = new Font("Segoe UI", 12f, FontStyle.Bold))
        using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var b = new SolidBrush(Color.White)) g.DrawString("COMBO ×3", f, b, slab, fmt);
        var bar = new RectangleF(262, 213, Width - 262 - 90, 14);
        using (var gp = Block3D.Rounded(bar, 7f)) using (var gb = new LinearGradientBrush(bar, Block3D.Mix(_p.Edge, Color.Black, 0.35f), Block3D.Mix(_p.Edge, Color.White, 0.05f), 90f)) g.FillPath(gb, gp);
        var fill = new RectangleF(bar.X, bar.Y, bar.Width * 0.6f, bar.Height);
        using (var fp = Block3D.Rounded(fill, 7f)) using (var fb = new LinearGradientBrush(fill, Block3D.Mix(tier, Color.White, 0.35f), Block3D.Mix(tier, Color.Black, 0.18f), 90f)) g.FillPath(fb, fp);

        using var small = new Font("Segoe UI", 9.5f);
        using var m = new SolidBrush(_p.Muted);
        g.DrawString("this bar drains: be quick!", small, m, new RectangleF(262, 234, Width - 262 - 30, 20));

        float w = 70, gap = 12, x0 = (Width - (5 * w + 4 * gap)) / 2f;
        for (int i = 0; i < 5; i++)
            Slab(g, new RectangleF(x0 + i * (w + gap), 300, w, 40), $"×{i + 1}", Tiers[i], Color.White, true, 13f);
        g.DrawString("1st word", small, m, new RectangleF(x0 - 10, 352, w + 20, 20), new StringFormat { Alignment = StringAlignment.Center });
        g.DrawString("max", small, m, new RectangleF(x0 + 4 * (w + gap) - 10, 352, w + 20, 20), new StringFormat { Alignment = StringAlignment.Center });
        g.DrawString("Miss the window and you start again at ×1.", small, m, new RectangleF(0, 392, Width, 22), new StringFormat { Alignment = StringAlignment.Center });
    }

    private void Powers(Graphics g)
    {
        float w = 112, gap = 12, x0 = (Width - (4 * w + 3 * gap)) / 2f;
        using var name = new Font("Segoe UI", 10f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 9f);
        using var ink = new SolidBrush(_p.Ink);
        using var m = new SolidBrush(_p.Muted);
        var center = new StringFormat { Alignment = StringAlignment.Center };
        for (int i = 0; i < 4; i++)
        {
            float x = x0 + i * (w + gap);
            var top = Block3D.Draw(g, new RectangleF(x + (w - 60) / 2f, 190, 60, 60), 7f, 12f, _p.Tile, _p.Edge);
            PowerBar.DrawIcon(g, i, top, PowerTints[i]);
            g.DrawString(PowerBar.Names[i], name, ink, new RectangleF(x - 6, 270, w + 12, 22), center);
            g.DrawString(PowerBar.Blurbs[i], small, m, new RectangleF(x - 4, 294, w + 8, 80), center);
        }
        g.DrawString("Power-ups are off in the daily challenge.", small, m, new RectangleF(0, 400, Width, 22), center);
    }

    private void More(Graphics g)
    {
        string[][] rows =
        {
            new[] { "Daily challenge", "One shared puzzle every day. Keep your streak going.  (Ctrl+D)" },
            new[] { "Levels", "Replay any level you've unlocked.  (Ctrl+L)" },
            new[] { "High scores", "Your best runs. Finish level 12 or restart to post one." },
            new[] { "Dark mode and sound", "Switch the look and mute the sound effects any time." },
        };
        using var name = new Font("Segoe UI", 11f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 9.5f);
        using var ink = new SolidBrush(_p.Ink);
        using var m = new SolidBrush(_p.Muted);
        for (int i = 0; i < rows.Length; i++)
        {
            var t = Block3D.Draw(g, new RectangleF(40, 188 + i * 70, Width - 80, 52), 6f, 10f, _p.Tile, _p.Edge);
            g.DrawString(rows[i][0], name, ink, t.X + 16, t.Y + 6);
            g.DrawString(rows[i][1], small, m, t.X + 16, t.Y + 28);
        }
    }
}

/// <summary>The tutorial window. It takes its keys before normal dialog handling, so arrows and Enter never move focus or press a button.</summary>
internal sealed class TutorialForm : Form
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Func<Keys, bool>? KeyHandler { get; set; }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if ((keyData & (Keys.Control | Keys.Alt)) == 0 && KeyHandler != null && KeyHandler(keyData & Keys.KeyCode)) return true;
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
