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

1. Download `RobRunAlerts-…-win-x64.zip` from the [latest release](../../releases/latest),
   extract it to a folder you can write to (e.g. Documents), and run `RobRunAlerts.exe`.
   If Windows says "Windows protected your PC", click **More info → Run anyway**.
2. Follow the **Setup** page in the app to create a Discord bot and pick a channel.
3. Click **Test Discord**, then play as normal with the app running and the chat visible.

Needs Windows 10 or 11 (64-bit). Your settings and bot token are stored only on your PC
(`%LOCALAPPDATA%\RobRunAlerts`).

## Feature requests and bugs

Open an [issue](../../issues/new) and say what you'd like added or what went wrong.
For a missed or wrong alert, turn on **OCR Debug → Save captures**, and attach the files
from **Open folder** for that time.

Updates are published on the [releases page](../../releases). The app checks for a new
release when it starts (and daily while running) and shows **Update available** in the
bottom bar; click it to download. Your version number is shown at the bottom right.

## Build from source

Visual Studio 2022 with the .NET 8 SDK: open `RobRunAlerts.sln` and run.

Releases are built by GitHub Actions: set `<Version>` in `RobRunAlerts/RobRunAlerts.csproj`,
then push a matching tag such as `v1.0.0`. The [workflow](.github/workflows/release.yml)
builds the zip (versioned from the tag) and publishes the release.

## Disclaimer

Fan-made tool, not affiliated with or endorsed by Kefir or ROB RUN. Use at your own risk.

## License

[MIT](LICENSE) © 2026 novexplay.com
