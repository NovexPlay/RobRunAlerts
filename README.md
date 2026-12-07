# Rob Run Alerts

Rob Run Alerts watches the ROB RUN game chat and posts raid alarms to your Discord
server, so you get notified when you're AFK.

It's free and open source, made by [novexplay.com](https://novexplay.com).

## How it works

It reads the game chat and posts raid messages to the Discord channel you pick.

It only reads what's on your screen (it takes a screenshot of the chat and turns it into
text), so it stays within Kefir's terms and conditions.

Keep in mind:

- **You need a security alarm installed on your buildings.** The tool can only pass on
  alarms the game shows in chat.
- **Your PC has to stay on with ROB RUN running** while you're away, and it's up to you
  to keep your account from being logged out.

## Getting started

You'll need a Discord server where you can add a bot.

1. Grab the zip from the [latest release](../../releases/latest), unzip it somewhere like
   your Documents folder and run `RobRunAlerts.exe`. Windows might warn you that it's from
   an unknown publisher. Click "More info" and then "Run anyway".
2. Open the Setup page in the app. It walks you through making a Discord bot and inviting
   it to your server, which takes about five minutes.
3. Paste your bot token in Settings, pick a channel and hit Test Discord. If the test
   message shows up, you're done. Leave it running while you play.

Your bot token and settings are saved on your PC in `%LOCALAPPDATA%\RobRunAlerts`. The
token is only ever sent to Discord, to post your alerts.

## Updates

New versions go up on the [releases page](../../releases). The app checks for them when
it starts and shows "Update available" in the bottom bar when there's one waiting.

## Ideas, bugs and missed alarms

Got an idea for a feature, or did it miss an alarm? [Open an issue](../../issues/new) and
tell us what happened. If an alarm was missed or read wrong, turn on Save captures in the
OCR Debug tab, wait for it to happen again, and attach those files. They show us exactly
what the app saw, which makes it much quicker to fix.

## Building it yourself

Open `RobRunAlerts.sln` in Visual Studio 2022 (with .NET 8) and press run. Releases are
built by GitHub Actions whenever a version tag like `v1.0.0` is pushed. See
[release.yml](.github/workflows/release.yml).

## Support us

[Buy us a coffee](https://ko-fi.com/novexplay)

## The small print

This is a fan-made tool. It isn't made by, affiliated with or endorsed by Kefir or ROB RUN.
Use it at your own risk.

Released under the [MIT license](LICENSE). © 2026 novexplay.com
