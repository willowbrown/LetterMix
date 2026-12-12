namespace LetterMix;

/// <summary>Player preferences that the effects code checks (sound lives in <see cref="Sounds.Muted"/>).</summary>
internal static class Prefs
{
    public static bool Shake { get; set; } = true;
    private static string _name = "";
    /// <summary>The player's name; empty until they have been asked.</summary>
    public static string PlayerName { get => _name; set { _name = Clean(value); if (_name.Length > 0) Profiles.Rename(Profiles.CurrentId, _name); } }
    public static string DisplayName => _name.Length == 0 ? "Player" : _name;
    /// <summary>Strips characters the save files use as separators, and limits the length.</summary>
    public static string Clean(string? s)
    {
        s = new string((s ?? "").Where(c => c != ',' && c != '|' && c != '=' && !char.IsControl(c)).ToArray()).Trim();
        return s.Length > 16 ? s[..16].Trim() : s;
    }
    public static bool Tips { get; set; } = true;
    public static bool Particles { get; set; } = true;
}
