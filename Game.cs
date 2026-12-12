using System.Reflection;

namespace LetterMix;

/// <summary>Done is how a daily challenge ends: there is no pass or fail, only a score.</summary>
public enum Phase { Play, Won, Lost, Done }

public enum PowerUp { Freeze, Time, Reveal, Double }

/// <summary>Outcome of using a power-up. <see cref="Word"/> is set by Reveal.</summary>
public readonly record struct PowerUseResult(bool Used, string? Word, bool LevelWon);

public enum SubmitResult { Empty, TooShort, AlreadyFound, NotInRound, NotAWord, Accepted, FullWord, GoalReachedNeedFull, LevelWon, AllFound }

/// <summary>Letters in the round, words needed, seconds allowed, and whether the full-length word is required.</summary>
public sealed record LevelDef(int Letters, int Goal, int Seconds, bool NeedFull);

public sealed class Game
{
    public static readonly LevelDef[] Levels =
    {
        new(4,  4, 120, false), new(4,  6, 100, false),
        new(5,  7, 120, false), new(5, 10, 110, false), new(5, 12, 100, false),
        new(6, 12, 130, false), new(6, 16, 120, false), new(6, 20, 110, true),
        new(7, 18, 140, true),  new(7, 24, 130, true),  new(7, 30, 120, true), new(7, 36, 110, true),
    };

    private readonly HashSet<string> _words;
    private readonly List<(string Word, int Count)> _roots;
    private readonly Random _rng = new();
    private string _lastRoot = "";

    public int LevelIndex { get; private set; }
    public int Score { get; private set; }
    public string Root { get; private set; } = "";
    public char[] Tiles { get; private set; } = Array.Empty<char>();
    public List<string> Answers { get; private set; } = new();
    public HashSet<string> Found { get; } = new();
    /// <summary>Indexes into <see cref="Tiles"/> of the letters typed so far.</summary>
    public List<int> Current { get; } = new();
    public int TimeLeft { get; private set; }

    // ---- power-ups ----
    public const int PowerCount = 4, MaxPerPower = 5, ExtraSeconds = 15, DoubleWords = 3;
    public const float FreezeSeconds = 8f;
    /// <summary>How many of each power-up the player holds (indexed by <see cref="PowerUp"/>); kept between levels.</summary>
    public int[] Powers { get; } = new int[PowerCount];
    public float FreezeLeft { get; private set; }
    public int DoubleLeft { get; private set; }
    public bool LastWasDoubled { get; private set; }
    private readonly List<PowerUp> _earned = new();

    /// <summary>Seconds you have after a word to find the next one and keep the combo going.</summary>
    public float ComboWindow => DailyMode ? 6f : Difficulty.ComboSeconds;
    public const int MaxMultiplier = 5;
    private float _secondAcc;
    /// <summary>Words found in a row, each within the combo window of the one before.</summary>
    public int Streak { get; private set; }
    public float ComboLeft { get; private set; }
    public int Multiplier => Math.Clamp(Streak, 1, MaxMultiplier);
    public float ComboFraction => ComboLeft / ComboWindow;
    /// <summary>Points the last accepted word earned (multiplier included) and the multiplier it had.</summary>
    public int LastAward { get; private set; }
    private double _bonusRemainder;
    public int LastMultiplier { get; private set; } = 1;
    public Phase Phase { get; private set; } = Phase.Play;
    public static readonly LevelDef DailyDef = new(7, int.MaxValue, 180, false);
    private LevelDef? _def; // the level as adjusted by the difficulty when it started
    public LevelDef Def => DailyMode ? DailyDef : _def ?? Levels[LevelIndex];
    /// <summary>Words needed to finish: the level's goal, or in a daily challenge every word there is.</summary>
    public int Goal => DailyMode ? Answers.Count : Def.Goal;

    // ---- daily challenge: one shared puzzle per calendar day, scored but never failed ----
    public bool DailyMode { get; private set; }
    public DateTime DailyDate { get; private set; }
    private int _scoreBackup;
    /// <summary>The score of the normal run, which a daily challenge leaves untouched.</summary>
    public int RunScore => DailyMode ? _scoreBackup : Score;

    /// <summary>Starts today's (or the given day's) puzzle. The same date always gives the same letters.</summary>
    public void StartDaily(DateTime date)
    {
        if (!DailyMode) _scoreBackup = Score;
        DailyMode = true;
        DailyDate = date.Date;
        Score = 0;
        StartLevel();
    }

    /// <summary>Leaves the daily challenge and goes back to the normal run where it stood.</summary>
    public void EndDaily()
    {
        if (!DailyMode) return;
        DailyMode = false;
        Score = _scoreBackup;
        StartLevel();
    }
    public bool IsLastLevel => LevelIndex == Levels.Length - 1;
    public string CurrentWord => new(Current.Select(i => Tiles[i]).ToArray());

    public Game(int level = 0, int score = 0, int[]? powers = null)
    {
        if (powers != null) for (int i = 0; i < PowerCount && i < powers.Length; i++) Powers[i] = Math.Clamp(powers[i], 0, MaxPerPower);
        _words = LoadLines("words.txt").ToHashSet();
        _roots = LoadLines("roots.txt")
            .Select(l => l.Split(':'))
            .Select(p => (p[0], int.Parse(p[1])))
            .ToList();
        LevelIndex = Math.Clamp(level, 0, Levels.Length - 1);
        Score = Math.Max(0, score);
    }

    private static IEnumerable<string> LoadLines(string resource)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)
                      ?? throw new InvalidOperationException("Missing resource " + resource);
        using var r = new StreamReader(s);
        return r.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static bool CanMake(string word, string letters)
    {
        Span<int> c = stackalloc int[26];
        foreach (char ch in letters) c[ch - 'a']++;
        foreach (char ch in word)
            if (--c[ch - 'a'] < 0) return false;
        return true;
    }

    public static int Points(string w) => w.Length switch { 3 => 1, 4 => 2, 5 => 4, 6 => 8, _ => 15 };

    public void Restart() => StartAt(0);

    /// <summary>
    /// Puts the game back to a saved state. With a root and tiles the level in progress is restored (found words and
    /// time left); otherwise the level simply starts fresh. Returns false if the saved level did not make sense.
    /// </summary>
    public bool Restore(int level, int score, int[] powers, string? root, string? tiles, IEnumerable<string> found, int timeLeft)
    {
        DailyMode = false;
        LevelIndex = Math.Clamp(level, 0, Levels.Length - 1);
        Score = Math.Max(0, score);
        for (int i = 0; i < PowerCount; i++) Powers[i] = i < powers.Length ? Math.Clamp(powers[i], 0, MaxPerPower) : 0;
        StartLevel();
        _earned.Clear();
        var d = Def;
        if (root == null || tiles == null || root.Length != d.Letters || !_roots.Any(r => r.Word == root)
            || tiles.Length != root.Length || !tiles.OrderBy(c => c).SequenceEqual(root.OrderBy(c => c)))
            return root == null; // a fresh level is a valid restore; a damaged save is not (the new level just started stays)
        Root = root; _lastRoot = root;
        Answers = _words.Where(w => CanMake(w, Root)).OrderBy(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).ToList();
        Tiles = tiles.ToCharArray();
        Found.Clear();
        foreach (var w in found) if (Answers.Contains(w)) Found.Add(w);
        Current.Clear();
        TimeLeft = Math.Clamp(timeLeft, 1, 3600);
        Phase = Phase.Play;
        return true;
    }

    /// <summary>Back to a brand-new game: level 1, no score and the starting power-ups.</summary>
    public void ResetProgress()
    {
        for (int i = 0; i < PowerCount; i++) Powers[i] = i < SaveData.StartingPowers.Length ? SaveData.StartingPowers[i] : 0;
        StartAt(0);
    }

    /// <summary>Begins a fresh run (score back to 0) at the given level.</summary>
    public void StartAt(int level)
    {
        DailyMode = false;
        LevelIndex = Math.Clamp(level, 0, Levels.Length - 1);
        Score = 0;
        StartLevel();
    }

    public void Advance()
    {
        if (Phase == Phase.Won) { if (IsLastLevel) { LevelIndex = 0; Score = 0; } else LevelIndex++; }
        StartLevel();
    }

    public void StartLevel()
    {
        _def = DailyMode ? null : Difficulty.Adjust(Levels[LevelIndex]);
        var d = Def;
        // a daily puzzle comes from a generator seeded by the date, so everyone gets the same letters that day
        var rng = DailyMode ? new Random(DailyDate.Year * 10000 + DailyDate.Month * 100 + DailyDate.Day) : _rng;
        List<(string Word, int Count)> pool;
        if (DailyMode)
            pool = _roots.Where(r => r.Word.Length == d.Letters && r.Count is >= 40 and <= 140)
                         .OrderBy(r => r.Word, StringComparer.Ordinal).ToList();
        else
        {
            pool = _roots.Where(r => r.Word.Length == d.Letters
                                      && r.Count >= (int)Math.Ceiling(d.Goal * 1.3)
                                      && r.Word != _lastRoot).ToList();
            if (pool.Count == 0)
                pool = _roots.Where(r => r.Word.Length == d.Letters).OrderByDescending(r => r.Count).Take(10).ToList();
        }
        Root = pool[rng.Next(pool.Count)].Word;
        _lastRoot = Root;
        Answers = _words.Where(w => CanMake(w, Root)).OrderBy(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).ToList();
        Tiles = Root.ToCharArray();
        do Shuffle(Tiles, rng); while (new string(Tiles) == Root);
        Found.Clear();
        Current.Clear();
        TimeLeft = d.Seconds + (DailyMode ? 0 : Prestige.BonusSeconds);
        Streak = 0; ComboLeft = 0; _secondAcc = 0; LastMultiplier = 1;
        FreezeLeft = 0; DoubleLeft = 0; LastWasDoubled = false;
        Phase = Phase.Play;
    }

    private void Shuffle(char[] a, Random? rng = null)
    {
        rng ??= _rng;
        for (int i = a.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
    }

    public void ShuffleTiles() { if (Phase != Phase.Play) return; Current.Clear(); Shuffle(Tiles); }

    public void Pick(int tile) { if (Phase == Phase.Play && !Current.Contains(tile)) Current.Add(tile); }

    public void PickLetter(char ch)
    {
        if (Phase != Phase.Play) return;
        for (int i = 0; i < Tiles.Length; i++)
            if (Tiles[i] == ch && !Current.Contains(i)) { Current.Add(i); return; }
    }

    public void Delete() { if (Current.Count > 0) Current.RemoveAt(Current.Count - 1); }

    /// <summary>Advances the level clock and the combo window by <paramref name="dt"/> seconds.</summary>
    /// <returns>True when the clock just ran out.</returns>
    public bool Update(float dt)
    {
        if (Phase != Phase.Play) return false;
        if (FreezeLeft > 0) { FreezeLeft = Math.Max(0f, FreezeLeft - dt); return false; } // the clock and the combo wait
        if (ComboLeft > 0)
        {
            ComboLeft -= dt;
            if (ComboLeft <= 0) { ComboLeft = 0; Streak = 0; }
        }
        _secondAcc += dt;
        while (_secondAcc >= 1f)
        {
            _secondAcc -= 1f;
            if (--TimeLeft > 0) continue;
            TimeLeft = 0;
            Finish(false);
            return true;
        }
        return false;
    }

    public int TimeBonus => TimeLeft / 10 * 2;

    public void Finish(bool win)
    {
        if (Phase != Phase.Play) return;
        Current.Clear();
        if (DailyMode) { Phase = Phase.Done; return; }
        Phase = win ? Phase.Won : Phase.Lost;
        if (win) { Score += TimeBonus; Earn(); }
    }

    public SubmitResult Submit()
    {
        string w = CurrentWord;
        if (w.Length == 0) return SubmitResult.Empty;
        if (w.Length < 3) { Current.Clear(); return SubmitResult.TooShort; }
        if (Found.Contains(w)) { Current.Clear(); return SubmitResult.AlreadyFound; }
        if (!Answers.Contains(w))
        {
            Current.Clear();
            return _words.Contains(w) ? SubmitResult.NotInRound : SubmitResult.NotAWord;
        }
        Found.Add(w);
        Streak = ComboLeft > 0 ? Streak + 1 : 1; // quick enough to extend the combo, otherwise it starts again
        ComboLeft = ComboWindow;
        LastMultiplier = Multiplier;
        LastWasDoubled = DoubleLeft > 0;
        if (LastWasDoubled) DoubleLeft--;
        LastAward = Points(w) * LastMultiplier * (LastWasDoubled ? 2 : 1);
        if (!DailyMode)
        {   // keep the fractional part so small words still add up to the full bonus over time
            double exact = LastAward * (100 + Prestige.BonusPercent) * Difficulty.PointsPercent / 10000.0 + _bonusRemainder;
            LastAward = (int)exact;
            _bonusRemainder = exact - LastAward;
        }
        Score += LastAward;
        if (Streak == MaxMultiplier && !DailyMode) Earn(); // a full-strength combo is rewarded
        Current.Clear();
        if (DailyMode)
        {
            if (Found.Count < Answers.Count) return w == Root ? SubmitResult.FullWord : SubmitResult.Accepted;
            Finish(true);
            return SubmitResult.AllFound;
        }
        if (Found.Count >= Def.Goal && (!Def.NeedFull || Found.Contains(Root)))
        {
            Finish(true);
            return SubmitResult.LevelWon;
        }
        if (w == Root) return SubmitResult.FullWord;
        return Found.Count >= Def.Goal ? SubmitResult.GoalReachedNeedFull : SubmitResult.Accepted;
    }

    /// <summary>Awards a random power-up (one the player has room for). Collected until <see cref="TakeEarned"/>.</summary>
    private void Earn()
    {
        int start = _rng.Next(PowerCount);
        for (int k = 0; k < PowerCount; k++)
        {
            int i = (start + k) % PowerCount;
            if (Powers[i] >= MaxPerPower) continue;
            Powers[i]++;
            _earned.Add((PowerUp)i);
            return;
        }
    }

    /// <summary>Power-ups earned since the last call.</summary>
    public List<PowerUp> TakeEarned() { var r = _earned.ToList(); _earned.Clear(); return r; }

    /// <summary>Spends one power-up. Does nothing (Used = false) if none is held or it has no use right now.</summary>
    public PowerUseResult Use(PowerUp p)
    {
        int i = (int)p;
        if (Phase != Phase.Play || DailyMode || Powers[i] <= 0) return default;
        switch (p)
        {
            case PowerUp.Freeze:
                if (FreezeLeft > 0) return default;
                FreezeLeft = FreezeSeconds;
                break;
            case PowerUp.Time:
                TimeLeft += ExtraSeconds;
                break;
            case PowerUp.Double:
                if (DoubleLeft > 0) return default;
                DoubleLeft = DoubleWords;
                break;
            case PowerUp.Reveal:
            {
                var pool = Answers.Where(a => !Found.Contains(a) && a != Root).ToList();
                if (pool.Count == 0) pool = Answers.Where(a => !Found.Contains(a)).ToList();
                if (pool.Count == 0) return default;
                string w = pool[_rng.Next(pool.Count)];
                Powers[i]--;
                Found.Add(w);
                Current.Clear();
                bool dbl = DoubleLeft > 0;
                if (dbl) DoubleLeft--;
                Score += Points(w) * (dbl ? 2 : 1); // earns points, but leaves the combo alone
                bool won = Found.Count >= Def.Goal && (!Def.NeedFull || Found.Contains(Root));
                if (won) Finish(true);
                return new PowerUseResult(true, w, won);
            }
        }
        Powers[i]--;
        return new PowerUseResult(true, null, false);
    }

    /// <summary>Reveals the first two letters of a word not found yet; costs a point.</summary>
    public string? Hint()
    {
        if (Phase != Phase.Play) return null;
        var w = Answers.FirstOrDefault(x => !Found.Contains(x) && x.Length < Root.Length)
                ?? Answers.FirstOrDefault(x => !Found.Contains(x));
        if (w == null) return null;
        Score = Math.Max(0, Score - 1);
        return $"Try: {w[..2].ToUpper()}… ({w.Length} letters) −1";
    }
}
