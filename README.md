# Rob Run Alerts

Sends a **Discord message** to your server when a raid alarm appears in ROB RUN chat.

Free, open source, made by [novexplay.com](https://novexplay.com).

## How it works

Run it on the PC you play ROB RUN on. Every few seconds it takes a screenshot of the
chat and converts it to text. When a line matches, it posts it to your Discord channel
through your own Discord bot.

It never reads game memory or files, changes the game or presses keys, so it stays
within Kefir's terms and conditions.

## What is sent

- Any **red** system message
- Any message with a word starting with **"raid"**

Nothing else is sent. Each message is sent once.

## Install

1. Download `RobRunAlarmRelay.exe` from the [latest release](../../releases/latest) and run it.
   If Windows says "Windows protected your PC", click **More info → Run anyway**.
2. Follow the **Setup** page in the app to create a Discord bot and pick a channel.
3. Click **Test Discord**, then play as normal with the app running and the chat visible.

Needs Windows 10 or 11 (64-bit). Your settings and bot token are stored only on your PC
(`%LOCALAPPDATA%\RobRunAlarmRelay`).

## Feature requests and bugs

Open an [issue](../../issues/new) and say what you'd like added or what went wrong.
For a missed or wrong alert, turn on **OCR Debug → Save captures**, and attach the files
from **Open folder** for that time.

Updates are published on the [releases page](../../releases). Click **Watch → Custom →
Releases** at the top of this page to be notified.

## Build from source

Visual Studio 2022 with the .NET 8 SDK: open `RobRunAlarmRelay.sln` and run.

```
dotnet publish RobRunAlarmRelay -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Disclaimer

Fan-made tool, not affiliated with or endorsed by Kefir or ROB RUN. Use at your own risk.

## License

[MIT](LICENSE) © 2026 novexplay.com
