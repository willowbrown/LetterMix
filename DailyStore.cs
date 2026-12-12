using System.Globalization;

namespace LetterMix;

internal sealed record DailyResult(DateTime Date, int Score, int Words, int Total, bool FullWord);

/// <summary>One result per calendar day, kept in %APPDATA%\LetterMix\daily.txt ("date|score|words|total|full").</summary>
internal static class DailyStore
{
    private static string FilePath => Profiles.PathFor("daily.txt");

    public static List<DailyResult> Load()
    {
        var list = new List<DailyResult>();
        try
        {
            foreach (var line in File.ReadAllLines(FilePath))
            {
                var p = line.Split('|');
                if (p.Length == 5
                    && DateTime.TryParseExact(p[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
                    && int.TryParse(p[1], out int score) && int.TryParse(p[2], out int words) && int.TryParse(p[3], out int total))
                    list.Add(new DailyResult(d, score, words, total, p[4] == "1"));
            }
        }
        catch { /* nothing played yet */ }
        return list.GroupBy(r => r.Date).Select(g => g.First()).OrderBy(r => r.Date).ToList();
    }

    public static DailyResult? For(DateTime date) => Load().FirstOrDefault(r => r.Date == date.Date);

    /// <summary>Records the day's result unless that day already has one (the first attempt counts).</summary>
    public static DailyResult Record(DateTime date, int score, int words, int total, bool full)
    {
        var existing = For(date);
        if (existing != null) return existing;
        var r = new DailyResult(date.Date, score, words, total, full);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.AppendAllText(FilePath, $"{r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}|{score}|{words}|{total}|{(full ? 1 : 0)}{Environment.NewLine}");
        }
        catch { /* the result just won't be remembered */ }
        return r;
    }

    /// <summary>Consecutive days played, counting back from today (or from yesterday if today isn't played yet).</summary>
    public static int Streak(DateTime today, IReadOnlyCollection<DailyResult> results)
    {
        var days = results.Select(r => r.Date).ToHashSet();
        var d = today.Date;
        if (!days.Contains(d)) d = d.AddDays(-1);
        int n = 0;
        while (days.Contains(d)) { n++; d = d.AddDays(-1); }
        return n;
    }
}
