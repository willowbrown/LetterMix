using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Globalization;

namespace LetterMix;

internal sealed record ProfileInfo(string Id, string Name);

/// <summary>
/// Several players on one computer. Each has a folder <c>%APPDATA%\LetterMix\players\&lt;id&gt;</c> holding their own save,
/// settings, statistics, achievements, points, prestige, daily results and save slots. The high-score table stays shared.
/// </summary>
internal static class Profiles
{
    /// <summary>Where all game data lives. The LETTERMIX_DATA environment variable can point it elsewhere (used for testing).</summary>
    public static readonly string Root = Environment.GetEnvironmentVariable("LETTERMIX_DATA") is { Length: > 0 } custom
        ? custom : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LetterMix");
    private static string ListFile => Path.Combine(Root, "profiles.txt");
    private static readonly string[] PerPlayerFiles = { "save.txt", "daily.txt", "stats.txt", "achievements.txt", "wallet.txt", "prestige.txt" };

    private static readonly List<ProfileInfo> List = new();
    private static string _current = "";
    private static bool _init;

    public static IReadOnlyList<ProfileInfo> All { get { Init(); return List; } }
    public static string CurrentId { get { Init(); return _current; } }
    public static string NameOf(string id) => List.FirstOrDefault(p => p.Id == id)?.Name ?? "Player";

    /// <summary>The current player's folder.</summary>
    public static string Dir { get { Init(); return Path.Combine(Root, "players", _current); } }
    public static string PathFor(string file) => Path.Combine(Dir, file);

    private static void Init()
    {
        if (_init) return;
        _init = true;
        try
        {
            if (File.Exists(ListFile))
                foreach (var line in File.ReadAllLines(ListFile))
                {
                    var kv = line.Split('=', 2);
                    if (kv.Length != 2) continue;
                    if (kv[0] == "current") _current = kv[1].Trim();
                    else if (kv[0] == "p") { var q = kv[1].Split('|', 2); if (q.Length == 2 && q[0].Length > 0) List.Add(new ProfileInfo(q[0], Prefs.Clean(q[1]))); }
                }
        }
        catch { }
        if (List.Count == 0)
        {
            // first run with profiles: whatever was saved before belongs to the first player
            string legacyName = "Player";
            try
            {
                var old = Path.Combine(Root, "save.txt");
                if (File.Exists(old)) { var p = File.ReadAllText(old).Trim().Split(','); if (p.Length > 13 && Prefs.Clean(p[13]).Length > 0) legacyName = Prefs.Clean(p[13]); }
            }
            catch { }
            var first = new ProfileInfo(MakeId(legacyName), legacyName);
            List.Add(first); _current = first.Id;
            Directory.CreateDirectory(Dir);
            foreach (var f in PerPlayerFiles) Move(Path.Combine(Root, f), Path.Combine(Dir, f));
            try { var slots = Path.Combine(Root, "slots"); if (Directory.Exists(slots)) Directory.Move(slots, Path.Combine(Dir, "slots")); } catch { }
            Write();
        }
        if (!List.Any(p => p.Id == _current)) { _current = List[0].Id; Write(); }
    }

    private static void Move(string from, string to) { try { if (File.Exists(from) && !File.Exists(to)) File.Move(from, to); } catch { } }

    private static void Write()
    {
        try
        {
            Directory.CreateDirectory(Root);
            File.WriteAllLines(ListFile, new[] { "current=" + _current }.Concat(List.Select(p => $"p={p.Id}|{p.Name}")));
        }
        catch { }
    }

    private static string MakeId(string name)
    {
        string slug = new string(name.ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray());
        if (slug.Length == 0) slug = "player";
        if (slug.Length > 20) slug = slug[..20];
        string id = "p-" + slug; int n = 2;
        while (List.Any(p => p.Id == id) || Directory.Exists(Path.Combine(Root, "players", id))) id = $"p-{slug}{n++}";
        return id;
    }

    public static string Create(string name)
    {
        Init();
        name = Prefs.Clean(name); if (name.Length == 0) name = "Player";
        var info = new ProfileInfo(MakeId(name), name);
        List.Add(info);
        try { Directory.CreateDirectory(Path.Combine(Root, "players", info.Id)); } catch { }
        Write();
        return info.Id;
    }

    public static void SetCurrent(string id) { Init(); if (List.Any(p => p.Id == id)) { _current = id; Write(); } }

    public static void Rename(string id, string name)
    {
        Init();
        name = Prefs.Clean(name);
        int i = List.FindIndex(p => p.Id == id);
        if (name.Length == 0 || i < 0 || List[i].Name == name) return;
        List[i] = List[i] with { Name = name };
        Write();
    }

    /// <summary>Deletes another player's profile and everything saved for them.</summary>
    public static bool Delete(string id)
    {
        Init();
        if (id == _current || List.Count <= 1) return false;
        try { var dir = Path.Combine(Root, "players", id); if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch { return false; }
        List.RemoveAll(p => p.Id == id);
        Write();
        return true;
    }

    /// <summary>Level reached and score from a player's save, for the player list.</summary>
    public static (int Level, int Score) Summary(string id)
    {
        try
        {
            var p = File.ReadAllText(Path.Combine(Root, "players", id, "save.txt")).Trim().Split(',');
            return (int.Parse(p[0], CultureInfo.InvariantCulture) + 1, int.Parse(p[1], CultureInfo.InvariantCulture));
        }
        catch { return (1, 0); }
    }
}

internal sealed class ProfileCard : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public ProfileInfo Info { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public bool IsCurrent { get; set; }

    public ProfileCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var face = Block3D.Draw(g, new RectangleF(4, 2, Width - 12, Height - 12), 6f, 10f, IsCurrent ? Block3D.Mix(p.Tile, p.Accent, 0.15f) : p.Tile, p.Edge);
        // initial badge
        var badge = new RectangleF(face.X + 12, face.Y + (face.Height - 44) / 2, 44, 44);
        using (var bb = new SolidBrush(IsCurrent ? p.Accent : p.Edge)) g.FillEllipse(bb, badge);
        using (var bf = new Font("Segoe UI", 16f, FontStyle.Bold))
        using (var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        using (var wb = new SolidBrush(IsCurrent ? Color.White : p.Ink))
            g.DrawString(Info.Name.Length > 0 ? char.ToUpperInvariant(Info.Name[0]).ToString() : "?", bf, wb, badge, fmt);
        using var name = new Font("Segoe UI", 12f, FontStyle.Bold);
        using var small = new Font("Segoe UI", 9.5f);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);
        var (lvl, score) = Profiles.Summary(Info.Id);
        g.DrawString(Info.Name, name, ink, new RectangleF(badge.Right + 12, face.Y + 8, face.Width - badge.Width - 36, 24), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
        g.DrawString(IsCurrent ? $"Playing now · Level {lvl} · {score:N0} points" : $"Level {lvl} · {score:N0} points", small, IsCurrent ? new SolidBrush(p.Accent) : mut, badge.Right + 12, face.Y + 34);
    }
}

internal static class PlayersDialog
{
    public enum Kind { None, Switch, New }
    public sealed record Result(Kind Kind, string Value);

    public static Result Show(IWin32Window owner, Palette p)
    {
        using var f = Dialogs.NewDialog("Players", new Size(520, 540), p);
        f.Controls.Add(new Label { Text = "Players", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(488, 40) });
        var note = new Label { ForeColor = p.Muted, Location = new Point(16, 56), Size = new Size(488, 24), Text = "Each player has their own progress, scores, stats and settings." };
        f.Controls.Add(note);
        var list = new Panel { Location = new Point(16, 88), Size = new Size(488, 340), AutoScroll = true, BackColor = p.Bg };
        f.Controls.Add(list);

        var result = new Result(Kind.None, "");
        var timers = new List<System.Windows.Forms.Timer>();

        void Build()
        {
            foreach (Control c in list.Controls.Cast<Control>().ToList()) { list.Controls.Remove(c); c.Dispose(); }
            int y = 0;
            foreach (var info in Profiles.All.ToList())
            {
                var id = info.Id; bool cur = id == Profiles.CurrentId;
                var card = new ProfileCard { Theme = p, Info = info, IsCurrent = cur, Location = new Point(0, y), Size = new Size(300, 84), BackColor = p.Bg };
                var play = Dialogs.NewButton(cur ? "Playing" : "Play", p, !cur);
                play.Width = 82; play.Location = new Point(304, y + 12);
                play.Click += (_, _) => { if (cur) { f.DialogResult = DialogResult.Cancel; return; } result = new Result(Kind.Switch, id); f.DialogResult = DialogResult.OK; };
                var del = Dialogs.NewButton("Delete", p, false);
                del.Width = 82; del.Location = new Point(392, y + 12);
                if (cur || Profiles.All.Count <= 1) del.Visible = false;
                else
                {
                    bool armed = false;
                    var t = new System.Windows.Forms.Timer { Interval = 4000 }; timers.Add(t);
                    t.Tick += (_, _) => { armed = false; t.Stop(); del.Text = "Delete"; };
                    del.Click += (_, _) =>
                    {
                        if (!armed) { armed = true; t.Start(); del.Text = "Sure?"; note.Text = $"Click again to delete {info.Name} and all their progress."; note.ForeColor = p.Accent; return; }
                        Profiles.Delete(id); note.Text = $"Deleted {info.Name}."; note.ForeColor = p.Ink; Build();
                    };
                }
                list.Controls.Add(card); list.Controls.Add(play); list.Controls.Add(del);
                y += 90;
            }
        }
        Build();

        var add = Dialogs.NewButton("New player", p, false);
        add.Location = new Point(16, 452);
        add.Click += (_, _) =>
        {
            string name = Dialogs.AskPlayerName(f, p, "", "", welcome: false);
            if (name.Length == 0) return;
            result = new Result(Kind.New, name); f.DialogResult = DialogResult.OK;
        };
        f.Controls.Add(add);
        var close = Dialogs.NewButton("Close", p, false);
        close.DialogResult = DialogResult.Cancel;
        close.Location = new Point(520 - close.Width - 16, 452);
        f.CancelButton = close;
        f.Controls.Add(close);
        f.FormClosed += (_, _) => timers.ForEach(t => t.Dispose());
        f.ShowDialog(owner);
        return result;
    }
}
