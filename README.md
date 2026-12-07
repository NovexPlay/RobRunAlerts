# ROB RUN Alert Relay

Windows tray application that monitors the ROB RUN in-game chat via local OCR and
forwards raid alarm notifications to Discord channels.

## How it works

1. Captures the ROB RUN game window's chat region using Windows Graphics Capture
2. Runs OCR on each frame (Windows built-in OCR engine)
3. Detects alarm messages (personal raid, clan raid, location raid)
4. Sends a message to the configured Discord channel(s) via a bot token

No server, no account, no database — just the app and a Discord bot token.

## Setup

1. Create a Discord bot at discord.com/developers
2. Add the bot to your Discord server with **Send Messages** permission
3. Open **Settings** in the app and enter:
   - Bot token
   - Channel ID for each alert type you want

## Project structure

```
RobRunAlertRelay.sln
RobRunAlertRelay/
├── Services/
│   ├── Capture/     Windows Graphics Capture (stub — awaiting Phase 1 screenshots)
│   ├── Ocr/         Windows OCR engine (stub — awaiting Phase 1 screenshots)
│   ├── Parser/      Alarm message classifier (stub — rules derived from screenshots)
│   ├── Dedup/       In-memory fingerprint cache (prevents duplicate alerts)
│   ├── Discord/     Discord API client + message formatter
│   └── Monitor/     Main capture → OCR → parse → send loop
├── Models/          AlarmEvent, AppSettings, EventHistoryItem
├── ViewModels/      MainViewModel (MVVM)
└── Storage/         (empty — no DB needed)
tests/fixtures/      OCR/parser test images and expected outputs
docs/
├── capture-profiles.md   Chat region coordinates (pending Phase 1)
└── game-policy-review.md Confirmed not bannable
```

## Build requirements

- Visual Studio 2022
- .NET desktop development workload
- Windows 10 SDK 10.0.20348.0

## Status

Capture, OCR and parser are stubbed — they compile and run but throw
`NotImplementedException`. Implement once real ROB RUN chat screenshots
are available (see `tests/fixtures/README.md`).
