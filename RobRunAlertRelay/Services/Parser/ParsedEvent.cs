using RobRunAlertRelay.Models;

namespace RobRunAlertRelay.Services.Parser;

public sealed record ParsedEvent(
    EventType EventType,
    string? TargetNickname,
    string? Location,
    string RawText,
    float Confidence
)
{
    public AlarmEvent ToAlarmEvent() => new()
    {
        EventType       = EventType,
        TargetNickname  = TargetNickname,
        Location        = Location,
        RawText         = RawText,
        OcrConfidence   = Confidence,
        ObservedAtUtc   = DateTime.UtcNow,
    };
}
