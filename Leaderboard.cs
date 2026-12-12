using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

internal sealed record BoardRow(string Name, int Score, string Detail, bool Highlight);

/// <summary>Podium for the top three and slabs for ranks 4-10.</summary>
internal sealed class BoardView : Control
{
    private List<BoardRow> _rows = new();
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Empty { get; set; } = "";

    public BoardView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    public void SetRows(List<BoardRow> rows, string empty) { _rows = rows; Empty = empty; Invalidate(); }

    private static readonly Color Gold = Color.FromArgb(240, 180, 30), Silver = Color.FromArgb(170, 178, 190), Bronze = Color.FromArgb(205, 127, 70);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var name = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 9f);
        using var big = new Font("Segoe UI", 20f, FontStyle.Bold);
        using var mid = new Font("Segoe UI", 11f, FontStyle.Bold);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        var center = new StringFormat { Alignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

        if (_rows.Count == 0)
        {
            g.DrawString(Empty, name, mut, new RectangleF(10, 40, Width - 20, 80), new StringFormat { Alignment = StringAlignment.Center });
            return;
        }

        // podium: order on screen is 2nd, 1st, 3rd
        int[] order = { 1, 0, 2 };
        int[] heights = { 96, 128, 74 };
        Color[] medals = { Silver, Gold, Bronze };
        float pw = 140, gap = 10, x0 = (Width - (3 * pw + 2 * gap)) / 2f, baseY = 196;
        for (int slot = 0; slot < 3; slot++)
        {
            int idx = order[slot];
            float x = x0 + slot * (pw + gap), h = heights[slot];
            var row = idx < _rows.Count ? _rows[idx] : null;
            Color c = row == null ? Block3D.Mix(p.Tile, p.Bg, 0.5f) : Block3D.Mix(p.Tile, medals[slot], 0.45f);
            var face = Block3D.Draw(g, new RectangleF(x, baseY - h, pw, h), 8f, 10f, c, Block3D.Mix(c, Color.Black, 0.35f));
            g.DrawString((idx + 1).ToString(), big, row == null ? mut : ink, new RectangleF(face.X, face.Y + 4, face.Width, 36), center);
            if (row == null) continue;
            if (row.Highlight)
                using (var pen = new Pen(p.Accent, 3f)) using (var path = Block3D.Rounded(new RectangleF(x, baseY - h, pw, h), 10f)) g.DrawPath(pen, path);
            g.DrawString(row.Name, name, ink, new RectangleF(x - 4, baseY - h - 46, pw + 8, 22), center);
            g.DrawString(row.Score.ToString("N0"), mid, new SolidBrush(p.Accent), new RectangleF(x - 4, baseY - h - 26, pw + 8, 22), center);
            g.DrawString(row.Detail, small, mut, new RectangleF(face.X + 2, face.Y + 44, face.Width - 4, 20), center);
        }

        // ranks 4-10
        float y = baseY + 26;
        for (int i = 3; i < Math.Min(_rows.Count, 10); i++, y += 38)
        {
            var row = _rows[i];
            var face = Block3D.Draw(g, new RectangleF(6, y, Width - 22, 28), 4f, 8f, row.Highlight ? Block3D.Mix(p.Tile, p.Accent, 0.3f) : p.Tile, p.Edge);
            g.DrawString($"{i + 1}", name, mut, new RectangleF(face.X + 4, face.Y + 4, 34, 22), center);
            g.DrawString(row.Name, name, ink, new RectangleF(face.X + 46, face.Y + 4, 180, 22));
            g.DrawString(row.Detail, small, mut, new RectangleF(face.X + 226, face.Y + 6, 120, 20));
            g.DrawString(row.Score.ToString("N0"), name, ink, new RectangleF(face.Right - 110, face.Y + 4, 100, 22), new StringFormat { Alignment = StringAlignment.Far });
        }
    }
}

internal static class LeaderboardDialog
{
    public static void Show(IWin32Window owner, Palette p, IReadOnlyList<HighScoreEntry> runs, HighScoreEntry? highlight)
    {
        var runRows = runs.OrderByDescending(r => r.Score).Take(10)
            .Select(r => new BoardRow(r.Name, r.Score, $"Level {r.Level} · {r.Date:d MMM yy}", highlight != null && r == highlight)).ToList();
        var dailyRows = DailyStore.Load().OrderByDescending(d => d.Score).ThenBy(d => d.Date).Take(10)
            .Select(d => new BoardRow($"{d.Date:ddd d MMM}", d.Score, $"{d.Words}/{d.Total} words" + (d.FullWord ? " ★" : ""), false)).ToList();

        using var f = Dialogs.NewDialog("Leaderboard", new Size(520, 640), p);
        f.Controls.Add(new Label { Text = "Leaderboard", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(300, 40) });
        var board = new BoardView { Theme = p, Location = new Point(16, 120), Size = new Size(488, 410), BackColor = p.Bg };
        var tabs = new Segmented3D("Runs", "Daily") { TopColor = p.Tile, SideColor = p.Edge, InkColor = p.Ink, AccentColor = p.Accent, BackColor = p.Bg, Location = new Point(16, 62) };
        void Fill()
        {
            if (tabs.SelectedIndex == 0) board.SetRows(runRows, "No runs yet. Finish level 12, or restart with some points, to get on the board.");
            else board.SetRows(dailyRows, "No daily challenges yet. Play today's puzzle to start your record.");
        }
        tabs.SelectedChanged += (_, _) => Fill();
        Fill();
        f.Controls.Add(tabs);
        f.Controls.Add(new Label
        {
            Text = $"{Prefs.DisplayName}'s best results", ForeColor = p.Muted, TextAlign = ContentAlignment.MiddleRight,
            Location = new Point(210, 70), Size = new Size(294, 30),
        });
        f.Controls.Add(board);
        var close = Dialogs.NewButton("Close", p, true);
        close.DialogResult = DialogResult.OK;
        close.Location = new Point(520 - close.Width - 16, 552);
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        f.KeyPreview = true;
        f.KeyDown += (_, e) => { if (e.KeyCode == Keys.Left) tabs.SelectedIndex = 0; else if (e.KeyCode == Keys.Right) tabs.SelectedIndex = 1; };
        f.ShowDialog(owner);
    }
}
