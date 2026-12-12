namespace LetterMix;

internal sealed record AchievementDef(string Id, string Title, string Description);

/// <summary>
/// Achievement rules and persistence (<c>%APPDATA%\LetterMix\achievements.txt</c>). Game events are reported through the
/// On… methods; anything newly earned is queued in <see cref="Pending"/> for the UI to announce.
/// </summary>
internal static class Achievements
{
    public static readonly AchievementDef[] All =
    {
        new("first_word", "First Word", "Find your first word."),
        new("words_100", "Wordsmith", "Find 100 words in total."),
        new("words_1000", "Walking Dictionary", "Find 1,000 words in total."),
        new("full_word", "Full House", "Find a word that uses every letter."),
        new("combo_3", "Heating Up", "Reach a ×3 combo."),
        new("combo_5", "On Fire", "Reach a ×5 combo."),
        new("level_1", "First Steps", "Clear level 1."),
        new("level_6", "Halfway There", "Clear level 6."),
        new("level_12", "Word Master", "Clear level 12."),
        new("speedy", "Speed Reader", "Clear a level with at least half the time left."),
        new("clutch", "Cutting It Close", "Clear a level with 5 seconds or less left."),
        new("purist", "Purist", "Clear level 5 or later without hints or power-ups."),
        new("score_250", "High Roller", "Reach 250 points in a single run."),
        new("all_powers", "Toolbox", "Use all four kinds of power-up."),
        new("daily_first", "Daily Habit", "Complete a daily challenge."),
        new("daily_all", "Perfectionist", "Find every word in a daily challenge."),
        new("daily_streak_3", "Three in a Row", "Complete the daily challenge 3 days running."),
        new("prestige_1", "Ascended", "Prestige for the first time."),
        new("prestige_5", "Legend", "Reach Prestige 5."),
        new("daily_streak_7", "Week Warrior", "Complete the daily challenge 7 days running."),
    };

    private static readonly Dictionary<string, DateTime> Got = new();
    private static int _words, _powerMask;
    private static bool _loaded;

    /// <summary>Achievements earned since the UI last drained the queue.</summary>
    public static readonly Queue<AchievementDef> Pending = new();

    private static string FilePath => Profiles.PathFor("achievements.txt");

    /// <summary>Forgets what is loaded so the next player's file is read.</summary>
    public static void Reload() { Got.Clear(); _words = _powerMask = 0; _loaded = false; Pending.Clear(); }

    public static int Count { get { Load(); return Got.Count; } }
    public static bool Has(string id) { Load(); return Got.ContainsKey(id); }
    public static DateTime? When(string id) { Load(); return Got.TryGetValue(id, out var d) ? d : null; }

    public static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (var raw in File.ReadAllLines(FilePath))
            {
                var line = raw.Trim();
                if (line.StartsWith("words=")) int.TryParse(line[6..], out _words);
                else if (line.StartsWith("powers=")) int.TryParse(line[7..], out _powerMask);
                else if (line.StartsWith("got="))
                {
                    var p = line[4..].Split('|');
                    if (p.Length == 2 && All.Any(a => a.Id == p[0]) && DateTime.TryParse(p[1], out var d)) Got[p[0]] = d;
                }
            }
        }
        catch { /* unreadable file: start clean */ }
    }

    private static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var lines = new List<string> { $"words={_words}", $"powers={_powerMask}" };
            lines.AddRange(Got.Select(kv => $"got={kv.Key}|{kv.Value:yyyy-MM-dd}"));
            File.WriteAllLines(FilePath, lines);
        }
        catch { /* progress still counts for this session */ }
    }

    private static void Unlock(string id)
    {
        Load();
        if (Got.ContainsKey(id)) return;
        Got[id] = DateTime.Today;
        Pending.Enqueue(All.First(a => a.Id == id));
    }

    /// <summary>A word was accepted. <paramref name="multiplier"/> is the combo it was scored at.</summary>
    public static void OnWord(bool fullWord, int multiplier, int runScore)
    {
        Load();
        _words++;
        Unlock("first_word");
        if (_words >= 100) Unlock("words_100");
        if (_words >= 1000) Unlock("words_1000");
        if (fullWord) Unlock("full_word");
        if (multiplier >= 3) Unlock("combo_3");
        if (multiplier >= 5) Unlock("combo_5");
        if (runScore >= 250) Unlock("score_250");
        Save();
    }

    public static void OnPower(PowerUp p)
    {
        Load();
        _powerMask |= 1 << (int)p;
        if (_powerMask == 0b1111) Unlock("all_powers");
        Save();
    }

    public static void OnLevelWon(int levelIndex, int timeLeft, int seconds, bool usedHelp, int runScore)
    {
        Load();
        int n = levelIndex + 1;
        if (n >= 1) Unlock("level_1");
        if (n >= 6) Unlock("level_6");
        if (n >= 12) Unlock("level_12");
        if (timeLeft * 2 >= seconds) Unlock("speedy");
        if (timeLeft <= 5) Unlock("clutch");
        if (n >= 5 && !usedHelp) Unlock("purist");
        if (runScore >= 250) Unlock("score_250");
        Save();
    }

    public static void OnPrestige(int stars)
    {
        Load();
        if (stars >= 1) Unlock("prestige_1");
        if (stars >= 5) Unlock("prestige_5");
        Save();
    }

    public static void OnDaily(bool allFound, int streak)
    {
        Load();
        Unlock("daily_first");
        if (allFound) Unlock("daily_all");
        if (streak >= 3) Unlock("daily_streak_3");
        if (streak >= 7) Unlock("daily_streak_7");
        Save();
    }
}
