using System.Globalization;

namespace LetterMix;

internal sealed record HighScoreEntry(string Name, int Score, int Level, DateTime Date);

/// <summary>Top-10 table kept in %APPDATA%\LetterMix\highscores.txt (one "name|score|level|date" line each).</summary>
internal static class HighScores
{
    public const int MaxEntries = 10;

    private static string FilePath => Path.Combine(Profiles.Root, "highscores.txt");

    public static List<HighScoreEntry> Load()
    {
        var list = new List<HighScoreEntry>();
        try
        {
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var p = line.Split('|');
                if (p.Length == 4
                    && int.TryParse(p[1], out int score)
                    && int.TryParse(p[2], out int level)
                    && DateTime.TryParseExact(p[3], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                    list.Add(new HighScoreEntry(p[0], score, level, date));
            }
        }
        catch { /* no table yet */ }
        return list.OrderByDescending(e => e.Score).Take(MaxEntries).ToList();
    }

    /// <summary>1-based place this score would take, or 0 if it would not make the table.</summary>
    public static int RankFor(int score)
    {
        if (score <= 0) return 0;
        var list = Load();
        int rank = list.Count(e => e.Score >= score) + 1; // ties rank below older entries
        return rank <= MaxEntries ? rank : 0;
    }

    public static string LastName() =>
        Load().OrderByDescending(e => e.Date).FirstOrDefault()?.Name ?? "Player";

    public static HighScoreEntry Add(string name, int score, int level)
    {
        name = name.Replace('|', ' ').Trim();
        if (name.Length == 0) name = "Player";
        var entry = new HighScoreEntry(name, score, level, DateTime.Today);
        var list = Load();
        int at = list.Count(e => e.Score >= score);
        list.Insert(at, entry);
        list = list.Take(MaxEntries).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllLines(FilePath, list.Select(e =>
                $"{e.Name}|{e.Score}|{e.Level}|{e.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"));
        }
        catch { /* the table just won't be remembered */ }
        return entry;
    }
}
