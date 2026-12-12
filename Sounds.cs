using System.Media;

namespace LetterMix;

/// <summary>Synthesises the game's sound effects in memory, so no audio files are needed.</summary>
internal static class Sounds
{
    private const int Rate = 22050;

    /// <summary>When true, no sound effects are played.</summary>
    public static bool Muted { get; set; }

    private static int _volume = 100;
    /// <summary>Loudness of the effects, 0-100. The tones are re-synthesised at the new level the next time they play.</summary>
    public static int Volume
    {
        get => _volume;
        set
        {
            value = Math.Clamp(value, 0, 100);
            if (value == _volume) return;
            _volume = value;
            _found = _power = _big = null;
        }
    }

    private static Lazy<SoundPlayer>? _found, _power, _big;
    private static Lazy<SoundPlayer> FoundSound => _found ??= new(() => Make(659.25, 880.0));            // E5 -> A5
    private static Lazy<SoundPlayer> PowerSound => _power ??= new(() => Make(392.0, 523.25, 659.25, 783.99, 1046.5));
    private static Lazy<SoundPlayer> BigSound => _big ??= new(() => Make(659.25, 830.61, 987.77, 1318.5)); // rising arpeggio

    /// <summary>A short two-note chime for a word found.</summary>
    public static void WordFound() => Play(FoundSound);

    /// <summary>A quick sweeping run up a chord: a power-up was earned or used.</summary>
    public static void PowerUp() => Play(PowerSound);

    /// <summary>A longer, brighter arpeggio for the full-length word or a finished level.</summary>
    public static void Big() => Play(BigSound);

    private static void Play(Lazy<SoundPlayer> p)
    {
        if (Muted || _volume == 0) return;
        try { p.Value.Play(); } catch { /* no audio device: stay silent */ }
    }

    private static SoundPlayer Make(params double[] freqs)
    {
        const double noteSeconds = 0.11, tailSeconds = 0.18;
        int noteLen = (int)(Rate * noteSeconds);
        int total = noteLen * (freqs.Length - 1) + (int)(Rate * tailSeconds);
        var pcm = new short[total];

        for (int n = 0; n < freqs.Length; n++)
        {
            int start = n * noteLen;
            int len = Math.Min(total - start, (int)(Rate * (n == freqs.Length - 1 ? tailSeconds : 0.25)));
            for (int i = 0; i < len; i++)
            {
                double t = (double)i / Rate;
                double env = Math.Min(1.0, i / 120.0) * Math.Exp(-t * 14);           // quick attack, smooth decay
                double s = Math.Sin(2 * Math.PI * freqs[n] * t)
                         + 0.3 * Math.Sin(2 * Math.PI * freqs[n] * 2 * t);          // a little brightness
                int v = pcm[start + i] + (int)(s * env * 7000 * Math.Pow(_volume / 100.0, 1.6)); // a curve, so the slider feels even
                pcm[start + i] = (short)Math.Clamp(v, short.MinValue, short.MaxValue);
            }
        }

        var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            int dataBytes = pcm.Length * 2;
            w.Write("RIFF"u8); w.Write(36 + dataBytes); w.Write("WAVE"u8);
            w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data"u8); w.Write(dataBytes);
            foreach (short s in pcm) w.Write(s);
        }
        ms.Position = 0;
        var player = new SoundPlayer(ms);
        player.Load();
        return player;
    }
}
