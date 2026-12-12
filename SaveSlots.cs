using System.ComponentModel;
using System.Globalization;

namespace LetterMix;

/// <summary>A saved game: the run (level, score, power-ups) and, if one was under way, the level in progress.</summary>
internal sealed record SlotData(
    DateTime Saved, int Level, int Score, int Unlocked, int[] Powers,
    string? Root, string? Tiles, string[] Found, int TimeLeft);

/// <summary>Three manual save slots kept as text files in <c>%APPDATA%\LetterMix\slots</c>.</summary>
internal static class SaveSlots
{
    public const int Count = 3;
    private static string Dir => Profiles.PathFor("slots");
    private static string PathFor(int slot) => Path.Combine(Dir, $"slot{slot + 1}.txt");

    public static SlotData? Load(int slot)
    {
        try
        {
            if (!File.Exists(PathFor(slot))) return null;
            var kv = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(PathFor(slot)))
            {
                var parts = line.Split('=', 2);
                if (parts.Length == 2) kv[parts[0].Trim()] = parts[1].Trim();
            }
            int I(string k, int d = 0) => kv.TryGetValue(k, out var v) && int.TryParse(v, out var n) ? n : d;
            var powers = new int[Game.PowerCount];
            if (kv.TryGetValue("powers", out var pw))
            {
                var q = pw.Split('.');
                for (int i = 0; i < powers.Length && i < q.Length; i++) powers[i] = Math.Clamp(int.TryParse(q[i], out var n) ? n : 0, 0, Game.MaxPerPower);
            }
            int level = Math.Clamp(I("level"), 0, Game.Levels.Length - 1);
            string? root = kv.GetValueOrDefault("root"), tiles = kv.GetValueOrDefault("tiles");
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(tiles)) { root = null; tiles = null; }
            var found = kv.TryGetValue("found", out var f) && f.Length > 0 ? f.Split(',') : Array.Empty<string>();
            DateTime.TryParse(kv.GetValueOrDefault("saved"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var when);
            return new SlotData(when, level, Math.Max(0, I("score")), Math.Clamp(I("unlocked"), 0, Game.Levels.Length), powers, root, tiles, found, Math.Max(1, I("time", 1)));
        }
        catch { return null; }
    }

    public static bool Save(int slot, SlotData d)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(PathFor(slot), new[]
            {
                "saved=" + d.Saved.ToString("s", CultureInfo.InvariantCulture),
                $"level={d.Level}", $"score={d.Score}", $"unlocked={d.Unlocked}", "powers=" + string.Join(".", d.Powers),
                "root=" + (d.Root ?? ""), "tiles=" + (d.Tiles ?? ""), "found=" + string.Join(",", d.Found), $"time={d.TimeLeft}",
            });
            return true;
        }
        catch { return false; }
    }
}

internal sealed class SlotCard : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public int Index { get; set; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public SlotData? Data { get; set; }

    public SlotCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var face = Block3D.Draw(g, new RectangleF(4, 2, Width - 12, Height - 12), 6f, 10f, Data == null ? Block3D.Mix(p.Tile, p.Bg, 0.45f) : p.Tile, p.Edge);
        using var head = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        using var line = new Font("Segoe UI", 9.5f);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        g.DrawString($"Slot {Index + 1}", head, Data == null ? mut : ink, face.X + 14, face.Y + 8);
        if (Data == null) { g.DrawString("Empty", line, mut, face.X + 14, face.Y + 34); return; }
        var d = Data;
        string state = d.Root != null ? $"{d.TimeLeft / 60}:{d.TimeLeft % 60:00} left, {d.Found.Length} words found" : "start of level";
        g.DrawString($"Level {d.Level + 1} · {d.Score:N0} points", line, ink, face.X + 14, face.Y + 34);
        g.DrawString(state, line, mut, face.X + 14, face.Y + 54);
        g.DrawString($"{d.Saved:d MMM yyyy HH:mm}", line, mut, new RectangleF(face.X, face.Y + 10, face.Width - 12, 20), new StringFormat { Alignment = StringAlignment.Far });
    }
}

internal static class SaveLoadDialog
{
    /// <summary>Opens the slots. <paramref name="save"/> writes the current game to a slot (null when saving is not possible).
    /// Returns the slot to load, or null.</summary>
    public static int? Show(IWin32Window owner, Palette p, Func<int, bool>? save, string? cannotSave)
    {
        using var f = Dialogs.NewDialog("Save / Load", new Size(520, 470), p);
        f.Controls.Add(new Label { Text = "Save / Load", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(488, 40) });
        var note = new Label { ForeColor = p.Muted, Location = new Point(16, 56), Size = new Size(488, 24), Text = cannotSave ?? "Saves keep your run and the level in progress." };
        f.Controls.Add(note);

        int? toLoad = null;
        var cards = new SlotCard[SaveSlots.Count];
        var timers = new List<System.Windows.Forms.Timer>();

        // a button that needs a second click when it could destroy something
        void Arm(Button3D b, string normal, Func<bool> risky, Action act)
        {
            bool armed = false;
            var t = new System.Windows.Forms.Timer { Interval = 4000 }; timers.Add(t);
            t.Tick += (_, _) => { armed = false; t.Stop(); b.Text = normal; };
            b.Click += (_, _) =>
            {
                if (risky() && !armed) { armed = true; t.Start(); b.Text = "Sure?"; return; }
                armed = false; t.Stop(); b.Text = normal; act();
            };
        }

        for (int i = 0; i < SaveSlots.Count; i++)
        {
            int slot = i;
            int y = 90 + i * 108;
            cards[i] = new SlotCard { Theme = p, Index = i, Data = SaveSlots.Load(i), Location = new Point(16, y), Size = new Size(300, 96), BackColor = p.Bg };
            f.Controls.Add(cards[i]);

            var saveBtn = Dialogs.NewButton("Save", p, false);
            var loadBtn = Dialogs.NewButton("Load", p, true);
            saveBtn.Width = loadBtn.Width = 82;
            saveBtn.Location = new Point(324, y + 14); loadBtn.Location = new Point(414, y + 14);
            Arm(saveBtn, "Save", () => cards[slot].Data != null, () =>
            {
                if (save == null) { note.Text = cannotSave ?? "Can't save right now."; note.ForeColor = p.Accent; return; }
                if (save(slot)) { cards[slot].Data = SaveSlots.Load(slot); cards[slot].Invalidate(); note.Text = $"Saved to slot {slot + 1}."; note.ForeColor = p.Ink; }
                else { note.Text = "Couldn't write the save file."; note.ForeColor = p.Accent; }
            });
            Arm(loadBtn, "Load", () => true, () =>
            {
                if (cards[slot].Data == null) { note.Text = $"Slot {slot + 1} is empty."; note.ForeColor = p.Accent; return; }
                toLoad = slot; f.DialogResult = DialogResult.OK;
            });
            f.Controls.Add(saveBtn); f.Controls.Add(loadBtn);
        }
        f.Controls.Add(new Label { Text = "Loading replaces the game you are playing now.", ForeColor = p.Muted, Location = new Point(16, 416), Size = new Size(350, 24) });
        var close = Dialogs.NewButton("Close", p, false);
        close.DialogResult = DialogResult.Cancel;
        close.Location = new Point(520 - close.Width - 16, 404);
        f.CancelButton = close;
        f.Controls.Add(close);
        f.FormClosed += (_, _) => timers.ForEach(t => t.Dispose());
        f.ShowDialog(owner);
        return toLoad;
    }
}
