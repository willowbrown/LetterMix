using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace LetterMix;

/// <summary>Lifetime statistics, kept in <c>%APPDATA%\LetterMix\stats.txt</c> as key=value lines.</summary>
internal static class Stats
{
    public static double PlaySeconds { get; private set; }
    public static int Words { get; private set; }
    public static int LevelsCleared { get; private set; }
    public static int LevelsFailed { get; private set; }
    public static int BestCombo { get; private set; }
    public static int BestRunScore { get; private set; }
    public static int FastestClear { get; private set; } // seconds, 0 = none yet
    public static int Powers { get; private set; }
    public static int FullWords { get; private set; }
    public static readonly int[] ByLength = new int[8]; // index = word length (3-7 used)

    private static bool _loaded;
    private static double _unsaved;

    private static string FilePath => Profiles.PathFor("stats.txt");

    /// <summary>Forgets what is loaded so the next player's file is read.</summary>
    public static void Reload()
    {
        PlaySeconds = 0; Words = LevelsCleared = LevelsFailed = BestCombo = BestRunScore = FastestClear = Powers = FullWords = 0;
        Array.Clear(ByLength); _unsaved = 0; _loaded = false;
    }

    public static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var kv = line.Split('=', 2);
                if (kv.Length != 2) continue;
                var v = kv[1].Trim();
                switch (kv[0].Trim())
                {
                    case "time": double.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var t); PlaySeconds = t; break;
                    case "words": Words = Int(v); break;
                    case "cleared": LevelsCleared = Int(v); break;
                    case "failed": LevelsFailed = Int(v); break;
                    case "combo": BestCombo = Int(v); break;
                    case "score": BestRunScore = Int(v); break;
                    case "fastest": FastestClear = Int(v); break;
                    case "powers": Powers = Int(v); break;
                    case "full": FullWords = Int(v); break;
                    case "bylen":
                        var q = v.Split(',');
                        for (int i = 0; i < ByLength.Length && i < q.Length; i++) ByLength[i] = Int(q[i]);
                        break;
                }
            }
        }
        catch { /* unreadable: start clean */ }
    }

    private static int Int(string s) => int.TryParse(s, out var n) ? Math.Max(0, n) : 0;

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllLines(FilePath, new[]
            {
                "time=" + PlaySeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
                $"words={Words}", $"cleared={LevelsCleared}", $"failed={LevelsFailed}", $"combo={BestCombo}", $"score={BestRunScore}",
                $"fastest={FastestClear}", $"powers={Powers}", $"full={FullWords}", "bylen=" + string.Join(",", ByLength),
            });
            _unsaved = 0;
        }
        catch { }
    }

    /// <summary>Counts seconds of actual play; saved every half minute (and with every other event).</summary>
    public static void AddTime(float dt)
    {
        Load();
        PlaySeconds += dt; _unsaved += dt;
        if (_unsaved >= 30) Save();
    }

    public static void OnWord(int length, bool fullWord, int multiplier, int runScore)
    {
        Load();
        Words++;
        if (length >= 0 && length < ByLength.Length) ByLength[length]++;
        if (fullWord) FullWords++;
        BestCombo = Math.Max(BestCombo, multiplier);
        BestRunScore = Math.Max(BestRunScore, runScore);
        Save();
    }

    public static void OnLevel(bool win, int secondsUsed)
    {
        Load();
        if (win)
        {
            LevelsCleared++;
            if (secondsUsed > 0 && (FastestClear == 0 || secondsUsed < FastestClear)) FastestClear = secondsUsed;
        }
        else LevelsFailed++;
        Save();
    }

    public static void OnPower() { Load(); Powers++; Save(); }

    public static void Flush() { if (_loaded && _unsaved > 0) Save(); }
}

/// <summary>Tiles of headline numbers and a bar chart of words found by length.</summary>
internal sealed class StatsPanel : Control
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public Palette Theme { get; set; } = null!;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)] public List<(string Label, string Value)> Tiles { get; set; } = new();

    public StatsPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; var p = Theme;
        g.Clear(p.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using var lab = new Font("Segoe UI", 9f);
        using var val = new Font("Segoe UI", 15f, FontStyle.Bold);
        using var ink = new SolidBrush(p.Ink);
        using var mut = new SolidBrush(p.Muted);

        const int cols = 3, gap = 10, th = 66;
        float tw = (Width - 14 - gap * (cols - 1)) / (float)cols;
        for (int i = 0; i < Tiles.Count; i++)
        {
            float x = 4 + i % cols * (tw + gap), y = 4 + i / cols * (th + 8);
            var f = Block3D.Draw(g, new RectangleF(x, y, tw, th - 8), 5f, 9f, p.Tile, p.Edge);
            g.DrawString(Tiles[i].Label, lab, mut, f.X + 10, f.Y + 5);
            g.DrawString(Tiles[i].Value, val, ink, new RectangleF(f.X + 10, f.Y + 22, f.Width - 14, 28));
        }

        // bars: words found by length
        float top = 4 + ((Tiles.Count + cols - 1) / cols) * (th + 8) + 14;
        using var head = new Font("Segoe UI", 11f, FontStyle.Bold);
        g.DrawString("Words found by length", head, ink, 6, top);
        int max = Math.Max(1, Enumerable.Range(3, 5).Max(n => Stats.ByLength[n]));
        float baseY = Height - 34, chartTop = top + 40, barW = 46, bg = (Width - 20 - 5 * barW) / 4f;
        for (int n = 3; n <= 7; n++)
        {
            float x = 10 + (n - 3) * (barW + bg);
            float h = Math.Max(4, (baseY - chartTop) * Stats.ByLength[n] / max);
            Color c = Block3D.Mix(p.Accent, p.Tile, (7 - n) * 0.11f);
            Block3D.Draw(g, new RectangleF(x, baseY - h, barW, h), 6f, 6f, c, Block3D.Mix(c, Color.Black, 0.4f));
            var fmt = new StringFormat { Alignment = StringAlignment.Center };
            g.DrawString(Stats.ByLength[n].ToString("N0"), lab, ink, new RectangleF(x - 10, baseY - h - 20, barW + 20, 18), fmt);
            g.DrawString($"{n} letters", lab, mut, new RectangleF(x - 14, baseY + 10, barW + 28, 18), fmt);
        }
    }
}

internal static class StatsDialog
{
    public static void Show(IWin32Window owner, Palette p, int unlockedLevels)
    {
        Stats.Load();
        var daily = DailyStore.Load();
        var t = TimeSpan.FromSeconds(Stats.PlaySeconds);
        string time = t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes}m" : $"{t.Minutes}m {t.Seconds:00}s";
        int played = Stats.LevelsCleared + Stats.LevelsFailed;
        string rate = played == 0 ? "–" : $"{100 * Stats.LevelsCleared / played}%";
        int best = daily.Count == 0 ? 0 : daily.Max(d => d.Score);
        var tiles = new List<(string, string)>
        {
            ("Time played", time),
            ("Words found", Stats.Words.ToString("N0")),
            ("Full-length words", Stats.FullWords.ToString("N0")),
            ("Levels cleared", Stats.LevelsCleared.ToString("N0")),
            ("Clear rate", rate),
            ("Furthest level", $"{Math.Max(1, unlockedLevels + (unlockedLevels < Game.Levels.Length ? 1 : 0))} / {Game.Levels.Length}"),
            ("Best combo", $"×{Math.Max(1, Stats.BestCombo)}"),
            ("Best run score", Stats.BestRunScore.ToString("N0")),
            ("Fastest clear", Stats.FastestClear == 0 ? "–" : $"{Stats.FastestClear / 60}:{Stats.FastestClear % 60:00}"),
            ("Power-ups used", Stats.Powers.ToString("N0")),
            ("Daily challenges", daily.Count.ToString("N0")),
            ("Best daily score", best.ToString("N0")),
        };
        using var f = Dialogs.NewDialog("Statistics", new Size(520, 640), p);
        f.Controls.Add(new Label { Text = $"{Prefs.DisplayName}'s statistics", Font = new Font("Segoe UI", 18f, FontStyle.Bold), Location = new Point(16, 12), Size = new Size(488, 40) });
        f.Controls.Add(new StatsPanel { Theme = p, Tiles = tiles, Location = new Point(16, 60), Size = new Size(488, 470), BackColor = p.Bg });
        var close = Dialogs.NewButton("Close", p, true);
        close.DialogResult = DialogResult.OK;
        close.Location = new Point(520 - close.Width - 16, 552);
        f.AcceptButton = close; f.CancelButton = close;
        f.Controls.Add(close);
        f.ShowDialog(owner);
    }
}
