namespace RobRunAlertRelay.Models;

public enum EventType { Personal, Clan, Location, Conflict, Unclassified }

public enum EventState { Queued, Sending, Sent, Failed }

public sealed record AlarmEvent
{
    public string EventId        { get; init; } = Guid.NewGuid().ToString();
    public EventType EventType   { get; init; }
    public string? TargetNickname { get; init; }
    public string? Location      { get; init; }
    public string RawText        { get; init; } = string.Empty;
    public DateTime ObservedAtUtc { get; init; } = DateTime.UtcNow;
    public float OcrConfidence   { get; init; }
    public string Source         { get; init; } = "chat";
}
