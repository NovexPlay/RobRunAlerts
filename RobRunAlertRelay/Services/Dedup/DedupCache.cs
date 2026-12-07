using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using RobRunAlertRelay.Services.Parser;

namespace RobRunAlertRelay.Services.Dedup;

/// <summary>
/// In-memory fingerprint cache. Prevents the same raid message — which may remain
/// visible in the chat across many capture frames — from producing duplicate events.
/// A re-arm window ensures a genuinely new raid with similar text is still reported.
/// </summary>
public sealed class DedupCache
{
    private readonly ConcurrentDictionary<string, DateTime> _seen = new();
    private readonly TimeSpan _window;

    public DedupCache(TimeSpan? window = null)
        => _window = window ?? TimeSpan.FromMinutes(10);

    /// <summary>
    /// Returns true if this is a new event and records its fingerprint.
    /// Returns false if the same fingerprint was seen within the dedup window.
    /// </summary>
    public bool TryAdd(ParsedEvent ev)
    {
        Prune();
        var fp = Fingerprint(ev);
        return _seen.TryAdd(fp, DateTime.UtcNow);
    }

    public static string Fingerprint(ParsedEvent ev)
    {
        var normalised = Regex.Replace(ev.RawText.Trim().ToLowerInvariant(), @"\s+", " ");
        var input = $"{ev.EventType}:{normalised}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash);
    }

    private void Prune()
    {
        var cutoff = DateTime.UtcNow - _window;
        foreach (var (key, ts) in _seen)
            if (ts < cutoff) _seen.TryRemove(key, out _);
    }
}
