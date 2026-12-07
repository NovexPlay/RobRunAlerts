using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Discord;

public static class MessageFormatter
{
    public static string Format(AlarmEvent ev)
    {
        var local  = ev.ObservedAtUtc.ToLocalTime();
        var tz     = TimeZoneInfo.Local.GetAbbreviation(local);
        var time   = $"{local:HH:mm:ss} {tz} ({ev.ObservedAtUtc:HH:mm:ss} UTC)";
        var player = ev.TargetNickname ?? "Unknown";
        var loc    = ev.Location       ?? "Unknown";

        return ev.EventType switch
        {
            EventType.Personal => string.Join("\n",
                "🚨 **ROB RUN — YOUR STRUCTURE IS BEING RAIDED**",
                $"Time: {time}",
                string.IsNullOrEmpty(ev.RawText) ? null : $"Details: {ev.RawText}"
            ).TrimEnd(),

            EventType.Clan => string.Join("\n",
                "🚨 **ROB RUN — CLAN MEMBER BEING RAIDED**",
                $"Player: {player}",
                $"Location: {loc}",
                $"Time: {time}"),

            EventType.Location => string.Join("\n",
                "⚠️ **ROB RUN — RAID DETECTED AT YOUR LOCATION**",
                $"Player: {player}",
                $"Location: {loc}",
                $"Time: {time}"),

            EventType.Conflict => string.Join("\n",
                "⚔️ **ROB RUN — CONFLICT START FOR DISTRICTS**",
                $"Time: {time}"),

            _ => $"ℹ️ **ROB RUN — ALARM**\nTime: {time}\n{ev.RawText}"
        };
    }
}

file static class TimeZoneExtensions
{
    public static string GetAbbreviation(this TimeZoneInfo tz, DateTime localTime)
    {
        // Use the display name's abbreviation where possible, fall back to offset
        var isDst    = tz.IsDaylightSavingTime(localTime);
        var name     = isDst ? tz.DaylightName : tz.StandardName;
        // Extract initials (e.g. "AUS Eastern Standard Time" → "AEST")
        var parts    = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var abbrev   = string.Concat(parts.Where(p => char.IsUpper(p[0])).Select(p => p[0]));
        return abbrev.Length >= 2 ? abbrev : tz.GetUtcOffset(localTime).ToString(@"UTC\+hh\:mm");
    }
}
