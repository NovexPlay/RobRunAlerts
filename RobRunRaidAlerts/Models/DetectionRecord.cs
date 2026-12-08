namespace RobRunRaidAlerts.Models;

public sealed class DetectionRecord
{
    public required DateTime  LocalTime   { get; init; }
    public required EventType EventType   { get; init; }
    public string?            Player      { get; init; }
    public string?            Location    { get; init; }
    public required string    SentTo      { get; init; }
    public required string    Status      { get; init; }

    public string LocalTimeDisplay => LocalTime.ToString("HH:mm:ss");

    /// <summary>Badge text in the Detections TYPE column.</summary>
    public string EventTypeDisplay => EventType == EventType.Alert ? "Raid Alerts" : EventType.ToString();

    public static DetectionRecord FromEvent(AlarmEvent ev, string sentTo, bool success) => new()
    {
        LocalTime = ev.ObservedAtUtc.ToLocalTime(),
        EventType = ev.EventType,
        Player    = ev.TargetNickname,
        Location  = ev.Location,
        SentTo    = sentTo,
        Status    = success ? "✓ Sent" : "✗ Failed"
    };
}
