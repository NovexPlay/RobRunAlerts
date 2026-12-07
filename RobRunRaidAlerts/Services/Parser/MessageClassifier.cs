using System.Text.RegularExpressions;
using RobRunRaidAlerts.Models;

namespace RobRunRaidAlerts.Services.Parser;

/// <summary>
/// Decides whether a confirmed chat line is relayed to Discord. This is the only path
/// to Discord.
///
/// Rules (set by the user, 2026-12-07 — the exact alert text isn't known yet):
///   • any red system-message line         → Alert
///   • any line containing a word "raid…"   → Alert  (raid, raids, raided, raiding, raider)
/// Everything else, including conflict messages, is not sent. Change these only on the
/// user's instruction.
/// </summary>
public static class MessageClassifier
{
    // Word-start match, so "afraid" or a name like "Braiden" doesn't trigger it.
    private static readonly Regex RaidWord = new(@"\braid", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The event type for this line, or null if it should not be relayed.</summary>
    public static EventType? Classify(string text, bool isRed)
    {
        if (isRed || RaidWord.IsMatch(text))
            return EventType.Alert;
        return null;
    }
}
