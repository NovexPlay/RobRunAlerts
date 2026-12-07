using System.Text;
using RobRunAlertRelay.Services.Ocr;

namespace RobRunAlertRelay.Services.Dedup;

/// <summary>One raw OCR read of a line and when its capture was taken.</summary>
public sealed record LineRead(string Text, float Confidence, bool IsRed, DateTime CapturedAt);

/// <summary>A chat line confirmed across captures, with every raw read that went into it.</summary>
/// <param name="IsRed">Most reads saw the line as red text.</param>
public sealed record ConfirmedLine(string Text, float Confidence, bool IsRed, IReadOnlyList<LineRead> Reads);

/// <summary>
/// Compares OCR reads of the same chat line across successive captures and only lets a
/// line through once the reads agree. Chat lines stay on screen for many captures, but
/// each capture reads them slightly differently because the scenery behind the text
/// changes ("21:52" vs "31:52", "Report sent" vs "Reportsent").
///
/// Per capture, each read is matched to the most similar line being tracked (≥ 80%
/// alike on lowercase letters/digits; same text at a different HH:MM minute is a
/// different line). A line is confirmed when:
///   • 2 reads are identical → that text, or
///   • 3 reads disagree → character-by-character majority vote, or
///   • it leaves the screen after 2+ reads → the highest-confidence read.
/// A line read only once is treated as noise. A new message arriving partway through
/// simply starts its own track. Confirmed lines are remembered for 10 minutes so a
/// line that stays visible is not reported again.
///
/// Not thread-safe: call from one monitoring loop. Use one instance per text colour.
/// </summary>
public sealed class LineConsensus
{
    private const double MinSimilarity = 0.80;
    private const int    MinKeyLength  = 6;
    private const int    VoteReads     = 3;
    private const int    MissedCapturesBeforeExpiry = 2;
    private static readonly TimeSpan Memory = TimeSpan.FromMinutes(10);

    private sealed class Track
    {
        public required LineKey Key;
        public readonly List<LineRead> Reads = new();
        public bool     Confirmed;
        public int      Missed;
        public DateTime LastSeenUtc;
    }

    private readonly List<Track> _tracks = new();

    /// <summary>Feeds one capture's reads; returns lines confirmed by this capture.</summary>
    public IReadOnlyList<ConfirmedLine> AddCapture(IReadOnlyList<OcrLine> reads, DateTime capturedAt)
    {
        var now       = DateTime.UtcNow;
        var matched   = new HashSet<Track>();
        var confirmed = new List<ConfirmedLine>();

        var items = reads
            .Select(r => (Read: r, Key: LineKey.From(r.Text)))
            .Where(x => x.Key.Full.Length >= MinKeyLength)
            .ToList();

        // Pair reads with tracks closest-first across the whole capture, so a read can't
        // steal a similar line's track ("22:15 Bob was arrested!" vs "22:15 Rob …") just
        // because it was processed first. Each track takes at most one read per capture —
        // two identical lines on screen at once are two tracks.
        var assigned = new Track?[items.Count];
        var pairs = new List<(double Score, int Item, Track Track)>();
        for (int i = 0; i < items.Count; i++)
            foreach (var t in _tracks)
            {
                double score = LineKey.Similarity(items[i].Key, t.Key);
                if (score >= MinSimilarity) pairs.Add((score, i, t));
            }
        foreach (var (_, i, t) in pairs.OrderByDescending(p => p.Score))
        {
            if (assigned[i] is not null || matched.Contains(t)) continue;
            assigned[i] = t;
            matched.Add(t);
        }

        for (int i = 0; i < items.Count; i++)
        {
            var (read, key) = items[i];
            var best = assigned[i];
            if (best is null)
            {
                best = new Track { Key = key };
                _tracks.Add(best);
                matched.Add(best);
            }

            best.Missed      = 0;
            best.LastSeenUtc = now;

            if (best.Confirmed) continue;
            best.Reads.Add(new LineRead(read.Text, read.Confidence, read.IsRed, capturedAt));
            if (TryConfirm(best, final: false) is { } c)
                confirmed.Add(c);
        }

        foreach (var t in _tracks)
        {
            if (matched.Contains(t) || t.Confirmed) continue;
            if (++t.Missed >= MissedCapturesBeforeExpiry && TryConfirm(t, final: true) is { } c)
                confirmed.Add(c);
        }

        _tracks.RemoveAll(t =>
            t.Confirmed ? now - t.LastSeenUtc > Memory
                        : t.Missed >= MissedCapturesBeforeExpiry);

        return confirmed;
    }

    private static ConfirmedLine? TryConfirm(Track t, bool final)
    {
        var reads = t.Reads;
        string? text = null;

        var agreed = reads.GroupBy(r => r.Text).FirstOrDefault(g => g.Count() >= 2);
        if (agreed is not null)
            text = agreed.Key;
        else if (reads.Count >= VoteReads)
            text = Vote(reads);
        else if (final && reads.Count >= 2)
            text = reads.MaxBy(r => r.Confidence)!.Text;

        if (text is null) return null;

        t.Confirmed = true;
        t.Key       = LineKey.From(text);
        return new ConfirmedLine(text, reads.Average(r => r.Confidence),
            reads.Count(r => r.IsRed) * 2 > reads.Count, reads.ToList());
    }

    /// <summary>
    /// Majority vote per character among the most common read length; with no two reads
    /// of the same length, the read closest to all the others.
    /// </summary>
    private static string Vote(List<LineRead> reads)
    {
        var group = reads.GroupBy(r => r.Text.Length)
            .OrderByDescending(g => g.Count())
            .ThenByDescending(g => g.Sum(r => r.Confidence))
            .First()
            .OrderByDescending(r => r.Confidence)
            .ToList();

        if (group.Count < 2)
            return reads.MinBy(r => reads.Sum(o => LineKey.Levenshtein(r.Text, o.Text)))!.Text;

        var sb = new StringBuilder(group[0].Text.Length);
        for (int i = 0; i < group[0].Text.Length; i++)
        {
            // Ties go to the highest-confidence read (group is sorted by confidence).
            char winner = group
                .GroupBy(r => r.Text[i])
                .OrderByDescending(g => g.Count())
                .First().Key;
            sb.Append(winner);
        }
        return sb.ToString();
    }

    /// <summary>Comparison form of a line: lowercase letters/digits, with the HH:MM split out.</summary>
    private sealed record LineKey(string Full, string Timeless, string? Minutes)
    {
        public static LineKey From(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (var c in text)
                if (char.IsLetterOrDigit(c))
                    sb.Append(char.ToLowerInvariant(c));

            var full     = sb.ToString();
            var timeless = full.TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            // "2152unclejay..." → "52". Null when there is no 4-digit HH:MM prefix.
            var minutes  = full.Length - timeless.Length == 4 ? full.Substring(2, 2) : null;
            return new LineKey(full, timeless, minutes);
        }

        /// <summary>0–1. Same text at a different minute is a separate event → 0.</summary>
        public static double Similarity(LineKey a, LineKey b)
        {
            if (a.Minutes != null && b.Minutes != null && a.Minutes != b.Minutes)
                return 0;

            double score = Ratio(a.Full, b.Full);
            // One read lost its timestamp entirely: compare the message part only.
            bool timestampMissing = a.Full.Length == a.Timeless.Length || b.Full.Length == b.Timeless.Length;
            if (timestampMissing)
                score = Math.Max(score, Ratio(a.Timeless, b.Timeless));
            return score;
        }

        private static double Ratio(string a, string b)
        {
            int max = Math.Max(a.Length, b.Length);
            return max == 0 ? 1 : 1.0 - (double)Levenshtein(a, b) / max;
        }

        public static int Levenshtein(string a, string b)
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
}
