using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Discord;

public static class MessageFormatter
{
    public static string Format(AlarmEvent ev)
    {
        var time   = ev.ObservedAtUtc.ToLocalTime().ToString("HH:mm:ss");
        var player = ev.TargetNickname ?? "Unknown";
        var loc    = ev.Location       ?? "Unknown";

        return ev.EventType switch
        {
            EventType.Personal => string.Join("\n",
                "🚨 **ROB RUN — YOUR STRUCTURE IS BEING RAIDED**",
                $"Detected: {time}",
                string.IsNullOrEmpty(ev.RawText) ? null : $"Details: {ev.RawText}"
            ).TrimEnd(),

            EventType.Clan => string.Join("\n",
                "🚨 **ROB RUN — CLAN MEMBER BEING RAIDED**",
                $"Player: {player}",
                $"Location: {loc}",
                $"Detected: {time}"),

            EventType.Location => string.Join("\n",
                "⚠️ **ROB RUN — RAID DETECTED AT YOUR LOCATION**",
                $"Player: {player}",
                $"Location: {loc}",
                $"Detected: {time}"),

            EventType.Conflict => string.Join("\n",
                "⚔️ **ROB RUN — CONFLICT START FOR DISTRICTS**",
                $"Detected: {time}"),

            _ => $"ℹ️ **ROB RUN — ALARM**\nDetected: {time}\n{ev.RawText}"
        };
    }
}
