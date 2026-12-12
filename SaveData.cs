namespace LetterMix;

/// <summary>Everything remembered between runs.</summary>
internal sealed record SaveState(
    int Level = 0, int Score = 0, bool? Dark = null, bool Muted = false, int Unlocked = 0, int[]? Powers = null, bool TutorialDone = false,
    int Theme = 0, bool Shake = true, bool Particles = true, bool Tips = true, int Difficulty = 1, int Volume = 100, string Name = "");

/// <summary>Stored in %APPDATA%\LetterMix\save.txt as: level,score,dark,muted,unlocked,freeze.time.reveal.double,tutorialDone,theme(0 system/1 light/2 dark),shake,particles,tips,difficulty(0 easy/1 normal/2 hard),volume,playerName</summary>
internal static class SaveData
{
    /// <summary>What a brand-new player starts with.</summary>
    public static readonly int[] StartingPowers = { 1, 1, 1, 0 };

    private static string FilePath => Profiles.PathFor("save.txt");

    public static SaveState Load()
    {
        try
        {
            var p = File.ReadAllText(FilePath).Trim().Split(',');
            int[] powers = (int[])StartingPowers.Clone();
            if (p.Length > 5)
            {
                var q = p[5].Split('.');
                for (int i = 0; i < powers.Length && i < q.Length; i++) powers[i] = Math.Max(0, int.Parse(q[i]));
            }
            return new SaveState(
                int.Parse(p[0]), int.Parse(p[1]),
                p.Length > 2 ? p[2] == "1" : null,
                p.Length > 3 && p[3] == "1",
                p.Length > 4 ? int.Parse(p[4]) : 0,
                powers,
                p.Length > 6 && p[6] == "1",
                p.Length > 7 ? int.Parse(p[7]) : p.Length > 2 ? (p[2] == "1" ? 2 : 1) : 0, // older saves: keep the look they had
                p.Length <= 8 || p[8] == "1",
                p.Length <= 9 || p[9] == "1",
                p.Length <= 10 || p[10] == "1",
                p.Length > 11 ? Math.Clamp(int.Parse(p[11]), 0, 2) : 1,
                p.Length > 12 ? Math.Clamp(int.Parse(p[12]), 0, 100) : 100,
                p.Length > 13 ? Prefs.Clean(p[13]) : "");
        }
        catch { return new SaveState(Powers: (int[])StartingPowers.Clone()); }
    }

    public static void Save(SaveState s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var powers = string.Join('.', s.Powers ?? StartingPowers);
            File.WriteAllText(FilePath, $"{s.Level},{s.Score},{(s.Dark == true ? 1 : 0)},{(s.Muted ? 1 : 0)},{s.Unlocked},{powers},{(s.TutorialDone ? 1 : 0)},{s.Theme},{(s.Shake ? 1 : 0)},{(s.Particles ? 1 : 0)},{(s.Tips ? 1 : 0)},{s.Difficulty},{s.Volume},{Prefs.Clean(s.Name)}");
        }
        catch { /* progress just won't be remembered */ }
    }
}
