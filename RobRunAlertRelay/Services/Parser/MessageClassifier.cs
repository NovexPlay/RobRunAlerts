using System.Text;
using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Parser;

/// <summary>
/// Decides what a confirmed chat line is from its text alone (text colour is not used).
/// A line is relayed to Discord only if a rule here matches it.
///
/// NO RULES YET — deliberately. The messages to relay (alert, conflict and raid
/// messages) have not been defined; until the user supplies their exact text, nothing
/// is sent to Discord. Add a rule only for message text the user has confirmed.
/// </summary>
public static class MessageClassifier
{
    // Normalised fragment (lowercase letters/digits only, so OCR spacing and punctuation
    // don't matter) → event type. e.g. ("conflictstartfordistricts", EventType.Conflict)
    private static readonly (string Fragment, EventType Type)[] Rules = [];

    /// <summary>The event type for this line, or null if it should not be relayed.</summary>
    public static EventType? Classify(string text)
    {
        var normalised = Normalise(text);
        foreach (var (fragment, type) in Rules)
            if (normalised.Contains(fragment, StringComparison.Ordinal))
                return type;
        return null;
    }

    private static string Normalise(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in text)
            if (char.IsLetterOrDigit(c))
                sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }
}
