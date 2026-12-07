using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace RobRunAlertRelay.Services.Dedup;

/// <summary>
/// In-memory fingerprint cache. Prevents the same alert text — which stays visible
/// in chat across many frames — from firing duplicate Discord messages.
/// </summary>
public sealed class DedupCache
{
    private readonly ConcurrentDictionary<string, DateTime> _seen = new();
    private readonly TimeSpan _window;

    public DedupCache(TimeSpan? window = null)
        => _window = window ?? TimeSpan.FromMinutes(10);

    public bool TryAdd(string rawText)
    {
        Prune();
        var fp = Fingerprint(rawText);
        return _seen.TryAdd(fp, DateTime.UtcNow);
    }

    private static string Fingerprint(string text)
    {
        var normalised = Regex.Replace(text.Trim().ToLowerInvariant(), @"\s+", " ");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalised)));
    }

    private void Prune()
    {
        var cutoff = DateTime.UtcNow - _window;
        foreach (var (key, ts) in _seen)
            if (ts < cutoff) _seen.TryRemove(key, out _);
    }
}
