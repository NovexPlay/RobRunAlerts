namespace RobRunAlertRelay.Models;

public sealed record EventHistoryItem(
    string EventId,
    EventType EventType,
    string? TargetNickname,
    string? Location,
    DateTime ObservedAtUtc,
    EventState State,
    string? ErrorMessage = null
);
