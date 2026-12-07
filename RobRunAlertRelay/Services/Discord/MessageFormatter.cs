using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Discord;

public static class MessageFormatter
{
    public static string Format(AlarmEvent ev)
    {
        var local  = ev.ObservedAtUtc.ToLocalTime();
        var tz     = GetTzAbbreviation(local);
        var time   = $"{local:HH:mm:ss} {tz} ({ev.ObservedAtUtc:HH:mm:ss} UTC)";
        var player = ev.TargetNickname ?? "Unknown";
        var loc    = ev.Location       ?? "Unknown";

        return ev.EventType switch
        {
            EventType.Alert => string.Join("\n",
                "🚨 **ROB RUN — ALERT**",
                $"Time: {time}",
                string.IsNullOrWhiteSpace(ev.RawText) ? string.Empty : $">>> {ev.RawText.Trim()}"
            ).TrimEnd(),

            EventType.Conflict => string.Join("\n",
                "⚔️ **ROB RUN — CONFLICT**",
                $"Time: {time}",
                string.IsNullOrWhiteSpace(ev.RawText) ? string.Empty : $">>> {ev.RawText.Trim()}"
            ).TrimEnd(),

            EventType.Personal => string.Join("\n",
                "🚨 **ROB RUN — YOUR STRUCTURE IS BEING RAIDED**",
                $"Time: {time}",
                string.IsNullOrWhiteSpace(ev.RawText) ? null : $"Details: {ev.RawText}"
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

            _ => $"ℹ️ **ROB RUN — ALARM**\nTime: {time}\n{ev.RawText}"
        };
    }

    private static string GetTzAbbreviation(DateTime localTime)
    {
        var tz     = TimeZoneInfo.Local;
        var isDst  = tz.IsDaylightSavingTime(localTime);
        var name   = isDst ? tz.DaylightName : tz.StandardName;
        var parts  = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var abbrev = string.Concat(parts.Where(p => p.Length > 0 && char.IsUpper(p[0])).Select(p => p[0]));
        return abbrev.Length >= 2 ? abbrev : tz.GetUtcOffset(localTime).ToString(@"UTC\+hh\:mm");
    }
}
