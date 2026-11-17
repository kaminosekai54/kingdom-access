using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace KingdomAccess.Speech;

/// <summary>
/// Mod sounds (WAV files in the Sounds folder). Users can replace them
/// by keeping the same file name.
/// </summary>
public static class Sounds
{
    [DllImport("winmm.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PlaySound(string pszSound, IntPtr hmod, uint fdwSound);

    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_FILENAME = 0x00020000;

    private static string _dir;
    internal static bool Enabled = true;

    internal static void Initialize(string modDirectory, bool enabled)
    {
        _dir = Path.Combine(modDirectory, "Sounds");
        Enabled = enabled;
    }

    private static readonly Dictionary<string, float[]> Loaded = new();

    /// <summary>Samples of a 16-bit, 44.1 kHz WAV file as left, right, left... or null for another format.</summary>
    private static float[] LoadStereo(string path)
    {
        try
        {
            byte[] b = File.ReadAllBytes(path);
            int format = 0, channels = 0, rate = 0, bits = 0, pos = 12;
            while (pos + 8 <= b.Length)
            {
                string chunk = System.Text.Encoding.ASCII.GetString(b, pos, 4);
                int size = BitConverter.ToInt32(b, pos + 4);
                if (size < 0) return null;
                if (chunk == "fmt ")
                {
                    format = BitConverter.ToInt16(b, pos + 8);
                    channels = BitConverter.ToInt16(b, pos + 10);
                    rate = BitConverter.ToInt32(b, pos + 12);
                    bits = BitConverter.ToInt16(b, pos + 22);
                }
                else if (chunk == "data")
                {
                    if (format != 1 || bits != 16 || rate != 44100 || channels is < 1 or > 2) return null;
                    int frames = Math.Min(size, b.Length - pos - 8) / (2 * channels);
                    var s = new float[frames * 2];
                    for (int i = 0; i < frames; i++)
                        for (int c = 0; c < 2; c++)
                            s[2 * i + c] = BitConverter.ToInt16(b, pos + 8 + (i * channels + Math.Min(c, channels - 1)) * 2) / 32768f;
                    return s;
                }
                pos += 8 + size + (size & 1);
            }
        }
        catch { }
        return null;
    }

    /// <summary>Plays Sounds\name.wav if it exists (without blocking the game).</summary>
    public static void Play(string name)
    {
        if (!Enabled || _dir == null) return;
        string path = Path.Combine(_dir, name + ".wav");
        if (!File.Exists(path)) return;
        float volume = GameAudio.Alerts;
        if (volume <= 0f || ModAudio.Volume <= 0f) return;
        // The mod's own output has a volume; Windows plays the file at full volume otherwise
        // (own output turned off or unavailable, or a replaced file in another format).
        if (!Loaded.TryGetValue(path, out var samples)) Loaded[path] = samples = LoadStereo(path);
        if (samples != null && ModAudio.PlayStereo(samples, volume)) return;
        try { PlaySound(path, IntPtr.Zero, SND_ASYNC | SND_FILENAME | SND_NODEFAULT); } catch { }
    }
}
