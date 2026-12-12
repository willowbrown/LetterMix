namespace LetterMix;

internal enum DifficultyLevel { Easy, Normal, Hard }

/// <summary>
/// Difficulty setting. Easy: 35% more time, 20% lower word goals, a longer combo window, 25% fewer points.
/// Hard: 20% less time, a shorter combo window, 25% more points. Applied from the next level; daily challenges always play as Normal.
/// </summary>
internal static class Difficulty
{
    public static DifficultyLevel Current { get; set; } = DifficultyLevel.Normal;

    public static float TimeFactor => Current switch { DifficultyLevel.Easy => 1.35f, DifficultyLevel.Hard => 0.8f, _ => 1f };
    public static float GoalFactor => Current == DifficultyLevel.Easy ? 0.8f : 1f;
    public static float ComboSeconds => Current switch { DifficultyLevel.Easy => 8f, DifficultyLevel.Hard => 4.5f, _ => 6f };
    public static int PointsPercent => Current switch { DifficultyLevel.Easy => 75, DifficultyLevel.Hard => 125, _ => 100 };

    public static LevelDef Adjust(LevelDef d) => d with
    {
        Goal = Math.Max(3, (int)Math.Round(d.Goal * GoalFactor)),
        Seconds = (int)Math.Round(d.Seconds * TimeFactor),
    };

    public static string Describe(DifficultyLevel l) => l switch
    {
        DifficultyLevel.Easy => "More time, lower goals, 25% fewer points",
        DifficultyLevel.Hard => "Less time, 25% more points",
        _ => "The standard game",
    };
}
