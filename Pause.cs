namespace LetterMix;

internal enum PauseChoice { Resume, Settings, SaveLoad, Help, GiveUp }

/// <summary>Covers the play area while the game is paused, so the letters cannot be studied with the clock stopped.</summary>
internal sealed class PauseCover : Control
{
    private Palette _p = null!;

    public PauseCover()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        Visible = false;
    }

    public void ShowCover(Palette p) { _p = p; BackColor = p.Bg; Visible = true; BringToFront(); Refresh(); }
    public void HideCover() => Visible = false;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(_p.Bg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var f = new Font("Segoe UI", 40f, FontStyle.Bold);
        var r = new RectangleF(0, Height / 2f - 70, Width, 80);
        var c = new StringFormat { Alignment = StringAlignment.Center };
        using var side = new SolidBrush(Block3D.Mix(_p.Accent, Color.Black, 0.45f));
        for (int i = 7; i >= 1; i--) g.DrawString("PAUSED", f, side, new RectangleF(r.X, r.Y + i, r.Width, r.Height), c);
        using var top = new SolidBrush(_p.Accent);
        g.DrawString("PAUSED", f, top, r, c);
    }
}

internal static class PauseDialog
{
    public static PauseChoice Show(IWin32Window owner, Palette p, string info)
    {
        using var f = Dialogs.NewDialog("Paused", new Size(380, 500), p);
        f.Controls.Add(new Label { Text = "Paused", Font = new Font("Segoe UI", 20f, FontStyle.Bold), Location = new Point(20, 14), Size = new Size(340, 44) });
        f.Controls.Add(new Label { Text = info, ForeColor = p.Muted, Location = new Point(22, 60), Size = new Size(336, 24) });

        var choice = PauseChoice.Resume;
        int y = 100;
        Button3D Add(string text, PauseChoice c, bool primary)
        {
            var b = Dialogs.NewButton(text, p, primary);
            b.Width = 300; // matching widths look tidier in a stack
            b.Location = new Point(40, y);
            b.Click += (_, _) => { choice = c; f.DialogResult = DialogResult.OK; };
            f.Controls.Add(b);
            y += 72;
            return b;
        }
        var resume = Add("Resume", PauseChoice.Resume, true);
        Add("Settings", PauseChoice.Settings, false);
        Add("Save / Load", PauseChoice.SaveLoad, false);
        Add("How to play", PauseChoice.Help, false);
        Add("Give up this level", PauseChoice.GiveUp, false);
        f.AcceptButton = resume;
        f.CancelButton = resume; // Esc resumes
        f.KeyPreview = true;
        f.KeyDown += (_, e) => { if (e.KeyCode == Keys.P) { choice = PauseChoice.Resume; f.DialogResult = DialogResult.OK; } };
        f.ShowDialog(owner);
        return choice;
    }
}
