// ROB RUN alarm message parser.
//
// PATTERN RULES ARE NOT YET IMPLEMENTED.
// Rules must be derived from real in-game screenshots (Phase 1).
// Do not invent patterns — wrong rules will produce missed or mislabelled events.
//
// Once sample messages are available, implement one rule per alarm type:
//
//   Personal  — message indicates the local player's own structure is being raided.
//               Requires either a fixed phrase or matching the player's configured nickname.
//
//   Clan      — message indicates another clan member is being raided.
//               Extract TargetNickname and Location if present.
//
//   Location  — message indicates a raid at the player's location.
//               TargetNickname may be absent (→ null, not "Unknown" in the parsed event).
//
//   Unclassified — alarm-related text that matches none of the above patterns.
//                  Kept locally; not forwarded to Discord.
//
// See tests/fixtures/README.md for the fixture format used to validate rules.

using System.Text.RegularExpressions;
using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Parser;

public sealed class RobRunParser : IEventParser
{
    // TODO: populate once Phase 1 chat screenshots are captured.
    // Each pattern should be derived from at least two independent example messages.
    private static readonly Regex[] PersonalPatterns  = [];
    private static readonly Regex[] ClanPatterns      = [];
    private static readonly Regex[] LocationPatterns  = [];

    public ParsedEvent? Parse(string ocrText)
    {
        if (string.IsNullOrWhiteSpace(ocrText))
            return null;

        var text = NormaliseWhitespace(ocrText);

        if (TryMatchPersonal(text, out var personal))
            return personal;

        if (TryMatchClan(text, out var clan))
            return clan;

        if (TryMatchLocation(text, out var location))
            return location;

        // Text present but no known pattern — keep as unclassified for diagnostics
        if (LooksAlarmRelated(text))
            return new ParsedEvent(EventType.Unclassified, null, null, text, 0f);

        return null;
    }

    private static bool TryMatchPersonal(string text, out ParsedEvent? result)
    {
        result = null;
        // TODO: implement using PersonalPatterns once available
        return false;
    }

    private static bool TryMatchClan(string text, out ParsedEvent? result)
    {
        result = null;
        // TODO: implement using ClanPatterns; extract nickname/location via named capture groups
        return false;
    }

    private static bool TryMatchLocation(string text, out ParsedEvent? result)
    {
        result = null;
        // TODO: implement using LocationPatterns
        return false;
    }

    private static bool LooksAlarmRelated(string text)
    {
        // TODO: add heuristic keywords once real messages are known
        return false;
    }

    private static string NormaliseWhitespace(string text)
        => Regex.Replace(text.Trim(), @"\s+", " ");
}
