# ROB RUN Alarm Relay

Get ROB RUN raid alarms on your phone. ROB RUN Alarm Relay watches the in-game chat
while you play and posts alarm messages to your Discord server, so you and your crew
find out about a raid even when you're away from the screen.

Free and open source. Created by [novexplay.com](https://novexplay.com).

- **Runs on your PC.** No account, no server, no login. Your Discord bot token stays on your machine.
- **Doesn't touch the game.** It only reads the pixels of the visible chat, like a screenshot.
  It does not read game memory, files or network traffic, inject anything or press keys.
- **Lives in the system tray** and starts watching as soon as ROB RUN is open.

## What gets sent to Discord

| Chat line | Sent to |
|-----------|---------|
| Any **red** system message | Alert channel |
| Any message with a word starting with **"raid"** (raid, raided, raiding…) | Alert channel |
| Everything else (arrests, player chat, join/leave) | Not sent |

Each message is sent once, even though it stays in chat for a while.

## Requirements

- Windows 10 or 11 (64-bit)
- ROB RUN
- A Discord server where you can add a bot

## Install

1. Download `RobRunAlarmRelay.exe` from the [latest release](../../releases/latest).
2. Run it. On first launch it downloads the English text-recognition data (one time only).
3. If Windows shows **"Windows protected your PC"**, click **More info → Run anyway**.

## Set up Discord (about 5 minutes)

The app's **Setup** page walks you through this too.

1. **Create a bot.** Open the [Discord developer portal](https://discord.com/developers/applications)
   → **New Application** → give it a name → **Create**. In the sidebar click **Bot** →
   **Reset Token** → copy the token.
2. **Invite it to your server.** In the sidebar click **OAuth2 → URL Generator**. Tick
   **bot** under Scopes and **Send Messages** under Bot Permissions. Open the generated
   URL, pick your server and click **Authorise**.
3. **Connect the app.** In the app open **Settings**, paste the token, click
   **Load Servers**, then pick your server and an Alert channel. Settings save automatically.
4. Click **Test Discord**. A test message should appear in your channel.

Keep your bot token private: anyone who has it can post as your bot. If it leaks, click
**Reset Token** in the developer portal and paste the new one into the app.

## Using it

Leave the app running while you play. A new alarm reaches Discord within about
10–15 seconds (the check interval is adjustable in **Settings**, default 5 seconds).

- **Detections** lists everything that was sent.
- **OCR Debug** shows what the app read from chat. Turn on **Save captures** to keep the
  images it read, which helps when reporting a problem.

### Tips

- Play with the chat visible in its normal place (bottom-left) and don't minimise the game.
- The capture area is calibrated for the default chat position. When the party member bar
  is showing, the oldest chat lines move out of view, but new messages are still caught.
- If something isn't detected, open an [issue](../../issues) and attach the matching
  files from the captures folder (**OCR Debug → Open folder**).

## Your data

Settings, including the bot token, are stored only on your PC in
`%LOCALAPPDATA%\RobRunAlarmRelay\settings.json`. Saved captures go to the
`ocr-captures` folder next to it. The app talks only to Discord, to send your messages,
and to GitHub once, to download the text-recognition data.

## Building from source

Requires Visual Studio 2022 with the **.NET desktop development** workload and the
.NET 8 SDK.

1. Clone the repo and open `RobRunAlarmRelay.sln`.
2. Build and run. The text-recognition data is downloaded on first launch, or you can
   place `eng.traineddata` from [tessdata_best](https://github.com/tesseract-ocr/tessdata_best)
   in `RobRunAlarmRelay/tessdata/` yourself.

To publish a single exe:

```
dotnet publish RobRunAlarmRelay -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

### How it works

1. Captures the chat area of the ROB RUN window (Windows `PrintWindow`).
2. Separates the red and yellow system text from the game scenery by colour and finds
   each chat line.
3. Reads each line with [Tesseract](https://github.com/tesseract-ocr/tesseract) OCR.
4. Compares several reads of the same line to correct OCR mistakes before trusting it.
5. Checks the line against the rules above and posts matches through your Discord bot.

```
RobRunAlarmRelay/
├── Models/          Settings and event models
├── Services/
│   ├── Capture/     Game window capture
│   ├── Ocr/         Colour keying, line finding, Tesseract
│   ├── Dedup/       Confirms lines across several reads
│   ├── Parser/      Decides what is sent to Discord
│   ├── Discord/     Discord API client and message format
│   └── Monitor/     Main loop
├── ViewModels/      UI state
└── *.xaml           Windows (main window, first-time download)
screenshots/         Real chat captures used to test the OCR
```

## Disclaimer

ROB RUN Alarm Relay is a fan-made tool. It is not affiliated with or endorsed by the
makers of ROB RUN. Use it at your own risk.

## License

[MIT](LICENSE) © 2026 novexplay.com
