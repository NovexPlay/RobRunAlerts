using System.Text;

namespace RobRunAlertRelay.Services.Dedup;

/// <summary>
/// In-memory cache of recently seen chat lines. Prevents a line that stays visible in
/// chat across many frames from being processed again.
///
/// Matching is fuzzy: OCR of the same on-screen line varies slightly between frames
/// (the scenery behind the text changes), e.g. "21:52 UncleJay was arrested!" vs
/// "31:52 UncleJay was arrested!", or a dropped space/timestamp. Lines are compared on
/// lowercase letters and digits only, and treated as the same if they are ≥ 80% similar.
/// Exception: when both reads carry a timestamp and the minutes differ, they are separate
/// events (the same message repeated later), not OCR jitter.
/// </summary>
public sealed class DedupCache
{
    private const double MinSimilarity = 0.80;

    private sealed record Entry(string Full, string Timeless, string? Minutes, DateTime SeenAtUtc);

    private readonly List<Entry> _seen = new();
    private readonly object _lock = new();
    private readonly TimeSpan _window;

    public DedupCache(TimeSpan? window = null)
        => _window = window ?? TimeSpan.FromMinutes(10);

    /// <summary>Returns true if the line is new (and records it); false if already seen.</summary>
    public bool TryAdd(string rawText)
    {
        var full     = Normalise(rawText);
        var timeless = full.TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        var minutes  = Minutes(full, timeless);
        var now      = DateTime.UtcNow;

        lock (_lock)
        {
            _seen.RemoveAll(e => now - e.SeenAtUtc > _window);

            foreach (var e in _seen)
            {
                if (minutes != null && e.Minutes != null && minutes != e.Minutes)
                    continue;
                if (Similar(full, e.Full))
                    return false;
                // One read lost its timestamp entirely: compare the message part only.
                bool timestampMissing = full.Length == timeless.Length || e.Full.Length == e.Timeless.Length;
                if (timestampMissing && Similar(timeless, e.Timeless))
                    return false;
            }

            _seen.Add(new Entry(full, timeless, minutes, now));
            return true;
        }
    }

    // "2152unclejay..." → "52". Null when the line has no HH:MM prefix.
    private static string? Minutes(string full, string timeless)
    {
        int digits = full.Length - timeless.Length;
        return digits == 4 ? full.Substring(2, 2) : null;
    }

    private static string Normalise(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    private static bool Similar(string a, string b)
    {
        int max = Math.Max(a.Length, b.Length);
        if (max == 0) return true;
        return 1.0 - (double)Levenshtein(a, b) / max >= MinSimilarity;
    }

    private static int Levenshtein(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var curr = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }
        return prev[b.Length];
    }
}
