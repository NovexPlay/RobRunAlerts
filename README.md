# ROB RUN Alarm Relay

Windows system tray app that monitors ROB RUN in-game chat via OCR and forwards raid and conflict alerts to Discord.

Created by [novexplay.com](https://novexplay.com).

**No server, no account, no login.** Just a bot token and a channel ID.

## How it works

1. Captures the ROB RUN game window's chat region using GDI `PrintWindow`
2. Scans each frame for red and yellow pixels (alert colours)
3. When found, crops to only those pixel rows and runs Windows built-in OCR on the strip
4. Classifies the extracted text:
   - **Red text** → Alert (raid alarm — sent verbatim)
   - **Yellow text containing "Conflict Start"** → Conflict event
   - **Other yellow** (arrests, join/leave notifications) → ignored
5. Deduplicates (10-minute SHA-256 window — same message in chat across frames only fires once)
6. Posts to the configured Discord channel(s) via bot token

## Setup (first time)

1. Create a Discord bot at `discord.com/developers/applications`
   - New Application → Bot section → Reset Token → copy token
2. Invite bot to your server: OAuth2 → URL Generator → scope: bot → permission: Send Messages
3. Open the app → **Settings** → paste token → **Load Servers** → pick server and channels → **Save**
4. Click **Test Discord** to verify — a test message should appear in your channel
5. Launch ROB RUN — monitoring starts automatically

## Alert types

| Colour | Type | Behaviour |
|--------|------|-----------|
| Red text | Alert | OCR text sent verbatim to Alert channel |
| Yellow — "Conflict Start…" | Conflict | OCR text sent to Conflict channel |
| Yellow — anything else | System message | Visible in OCR Debug tab, not relayed |

## Build

- Visual Studio 2022 (.NET desktop development workload)
- .NET 8 SDK
- Windows 10 SDK 10.0.20348.0
- No extra NuGet packages beyond the three listed in the .csproj

```
RobRunAlarmRelay.sln
```

## Project structure

```
RobRunAlarmRelay/
├── Models/
│   ├── AlarmEvent.cs          Core event model (EventType enum, AlarmEvent record)
│   ├── AppSettings.cs         All config — bot token, channel IDs, capture interval
│   └── DetectionRecord.cs     Row model for the Detections table
├── Services/
│   ├── Capture/               GDI PrintWindow capture, percentage-based chat crop
│   ├── Detection/             ColorDetector — scans BGRA pixels, returns row bounds
│   ├── Ocr/                   Windows.Media.Ocr engine (BitmapEncoder pipeline)
│   ├── Dedup/                 SHA-256 fingerprint cache, 10-minute window
│   ├── Discord/               DiscordClient (HTTP), MessageFormatter, GuildInfo/ChannelInfo
│   └── Monitor/               ChatMonitor — main loop, colour→crop→OCR→classify→send
├── ViewModels/
│   └── MainViewModel.cs       MVVM: status, detections list, test command
├── BoolToGreenGreyConverter.cs  Status dot colours
├── InverseBoolToVisibilityConverter.cs
├── App.xaml / App.xaml.cs     Wiring, tray icon, auto-start on launch
├── MainWindow.xaml/.cs        Left sidebar nav + right content pane
└── screenshots/               Reference screenshots for chat region calibration
```

## Configuration file

Stored at `%LOCALAPPDATA%\RobRunAlarmRelay\settings.json`.

Key fields:
- `BotToken` — Discord bot token
- `AlertChannelId` / `AlertChannelName` — target channel for red-text alerts
- `ConflictChannelId` / `ConflictChannelName` — target channel for conflict messages
- `PollIntervalMs` — capture interval in ms (default: 2000)
- `ChatLeft/Top/Width/Height` — chat region as fractions of window size (default: 0%, 38%, 22%, 25% — calibrated for 4K)

## Status

| Component | State |
|-----------|-------|
| Window capture (GDI PrintWindow) | ✅ Working |
| OCR (Windows.Media.Ocr) | ✅ Working |
| Colour detection (red/yellow pixel scan) | ✅ Working |
| Row-level crop before OCR | ✅ Working |
| Conflict detection ("Conflict Start") | ✅ Working |
| Alert detection (red text) | ✅ Implemented — awaiting live test with raid |
| Discord HTTP send | ✅ Working (Test Discord confirmed) |
| Settings — server/channel picker | ✅ Working |
| Left sidebar UI | ✅ Working |
| UI modernisation (theme, colours) | ⏳ Pending — Phase 2 |
| Yellow message parser (arrests etc.) | ⏳ Pending — need exact message text from OCR Debug |
| Alert text parsing (player/location) | ⏳ Pending — need exact red message text |
| Single .exe publish | ⏳ Not yet run |

## Publish single .exe

```
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## License

[MIT](LICENSE) © 2026 novexplay.com
