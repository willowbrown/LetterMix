using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>Tips shown on the screen between levels.</summary>
internal static class Tips
{
    private static readonly string[] General =
    {
        "Short words add up. Three-letter words are worth little, but they keep your combo alive.",
        "Find each word within 6 seconds of the last to build a combo, up to ×5. A ×5 streak also earns you a power-up.",
        "Stuck? Press Space to shuffle the tiles. A new arrangement often shows words you missed.",
        "Hint costs 1 point, which is far cheaper than losing time staring at the tiles.",
        "Save Freeze for the last seconds of a hard level. It stops both the clock and your combo timer.",
        "Use Double points while your combo is high. It doubles the next 3 words.",
        "Plurals count: try adding S, and look for -ED, -ER and -ING endings if the letters allow.",
        "Longer words score far more: a 7-letter word is worth 15 points against 1 for a 3-letter word.",
        "Look for the full-length word early. It often unlocks the smaller words hidden inside it.",
        "Clearing a level earns a time bonus, and a power-up. Finishing fast pays twice.",
        "The daily challenge has no power-ups, so practise your combos in it. Your streak is shown on its screen.",
        "Typing is quicker than clicking: letters go straight into the word, Enter submits and Backspace deletes.",
    };

    private static readonly Dictionary<int, string> ForLevel = new()
    {
        [2] = "Nice start. Level 2 is still 4 letters, with a higher goal and a little less time.",
        [4] = "From here the goals grow. Find the common words first, then hunt for the long ones.",
        [6] = "Six letters are coming. Words get longer and the full-length word is worth a lot.",
        [7] = "Another 6-letter level with a bigger goal. Keep your combo going to score faster.",
        [8] = "From this level you must find the full-length word as well as reach the word goal.",
        [9] = "Seven letters now, and the full word is required every time. Try rearranging the tiles to spot it.",
        [12] = "This is the last level. Spend your power-ups, you will not need them afterwards!",
    };

    private static int _last = -1;

    /// <summary>The tip for the level about to start (1-based), or a random general tip.</summary>
    public static string For(int nextLevel)
    {
        _last = -1;
        return ForLevel.TryGetValue(nextLevel, out var t) ? t : Random();
    }

    public static string Random()
    {
        int i;
        do i = System.Random.Shared.Next(General.Length); while (i == _last && General.Length > 1);
        _last = i;
        return General[i];
    }
}

internal sealed class TipCard : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Tip { get; set; } = "";
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public string Info { get; set; } = "";

    public TipCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var face = Block3D.Draw(g, new RectangleF(4, 4, Width - 14, Height - 16), 8f, 14f, p.Tile, p.Edge);

        // a little bulb badge
        var badge = new RectangleF(face.X + 20, face.Y + 20, 44, 44);
        using (var sh = new SolidBrush(Color.FromArgb(60, 0, 0, 0))) g.FillEllipse(sh, badge.X, badge.Y + 4, badge.Width, badge.Height);
        using (var gb = new LinearGradientBrush(badge, Color.FromArgb(255, 220, 110), Color.FromArgb(240, 170, 30), 90f)) g.FillEllipse(gb, badge);
        using (var pen = new Pen(Color.White, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
        {
            g.DrawArc(pen, badge.X + 12, badge.Y + 9, 20, 20, 150, 240);
            g.DrawLine(pen, badge.X + 17, badge.Y + 33, badge.X + 27, badge.Y + 33);
        }
        using var head = new Font("Segoe UI", 11f, FontStyle.Bold);
        using var body = new Font("Segoe UI", 13f);
        using var small = new Font("Segoe UI", 9.5f);
        using var acc = new SolidBrush(p.Accent);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        g.DrawString("TIP", head, acc, face.X + 78, face.Y + 22);
        g.DrawString(Info, small, mut, face.X + 78, face.Y + 42);
        g.DrawString(Tip, body, ink, new RectangleF(face.X + 24, face.Y + 84, face.Width - 48, face.Height - 96));
    }
}

internal static class TipsDialog
{
    /// <summary>Shows a tip for the level about to start. Returns after the player presses Start.</summary>
    public static void Show(IWin32Window owner, Palette p, int level, LevelDef def)
    {
        using var f = Dialogs.NewDialog($"Level {level}", new Size(520, 470), p);
        f.Controls.Add(new Label { Text = $"Level {level}", Font = new Font("Segoe UI", 20f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(488, 44) });
        string info = $"{def.Letters} letters · find {def.Goal} words · {def.Seconds / 60}:{def.Seconds % 60:00}" + (def.NeedFull ? " · full word needed" : "");
        var card = new TipCard { Theme = p, Info = info, Tip = Tips.For(level), Location = new Point(16, 64), Size = new Size(488, 230) };
        f.Controls.Add(card);

        var another = Dialogs.NewButton("Another tip", p, false);
        another.Location = new Point(16, 306);
        another.Click += (_, _) => { card.Tip = Tips.Random(); card.Invalidate(); };
        f.Controls.Add(another);

        var sw = new Switch3D { OnColor = p.Accent, OffColor = p.Edge, KnobColor = p.Tile, KnobSideColor = p.Edge, BackColor = p.Bg };
        sw.SetCheckedSilently(Prefs.Tips);
        sw.CheckedChanged += (_, _) => Prefs.Tips = sw.Checked;
        sw.Location = new Point(16, 372);
        f.Controls.Add(sw);
        f.Controls.Add(new Label { Text = "Show tips between levels", ForeColor = p.Muted, Location = new Point(98, 381), Size = new Size(220, 24) });

        var start = Dialogs.NewButton("Start", p, true);
        start.DialogResult = DialogResult.OK;
        start.Location = new Point(520 - start.Width - 16, 372);
        f.AcceptButton = start; f.CancelButton = start;
        f.Controls.Add(start);
        f.ShowDialog(owner);
    }
}
