# Rob Run Raid Alerts

Rob Run Raid Alerts watches the ROB RUN game chat and posts raid alarms to your Discord
server, so you get notified when you're AFK.

It's free and open source, made by [novexplay.com](https://novexplay.com).

## How it works

It reads the game chat and posts raid messages to the Discord channel you pick.

Every message is read from at least two screenshots, and the reads are checked against each
other before anything is sent. That way one bad read doesn't send you a wrong alarm.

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
   your Documents folder and run `RobRunRaidAlerts.exe`.
2. Open the Setup page in the app. It walks you through making a Discord bot and inviting
   it to your server, which takes about five minutes.
3. Paste your bot token in Settings, pick a channel and hit Test Discord. If the test
   message shows up, you're done. Leave it running while you play.

Your bot token and settings are saved on your PC in `%LOCALAPPDATA%\RobRunRaidAlerts`. The
token is only ever sent to Discord, to post your alerts.

## Updates

New versions go up on the [releases page](../../releases). The app checks for them when
it starts and shows "Update available" in the bottom bar when there's one waiting.

## Ideas, bugs and missed alarms

[Open an issue](../../issues/new/choose) and pick a form:

- **Missed or wrong alarm** if an alarm didn't reach Discord or came through wrong. Turn on
  Debug in the OCR Debug tab first (it keeps running in the background), and attach the
  saved captures. They show us exactly what
  the app saw, which makes it much quicker to fix.
- **Feature request** for anything you'd like it to do.

## Roadmap

**Code signing.** Right now the app isn't signed, so Windows shows a "Windows protected your
PC" warning the first time you run it (click "More info" and then "Run anyway"). Signing
attaches a certificate to the app that proves it comes from us and hasn't been changed by
anyone else. Windows trusts signed apps, so the warning goes away. The certificate costs a
few hundred dollars a year, so we'll add it once donations cover it. If you'd like to help,
[buy us a coffee](https://ko-fi.com/novexplay).

## Building it yourself

Open `RobRunRaidAlerts.sln` in Visual Studio 2022 (with .NET 8) and press run. Releases are
built by GitHub Actions whenever a version tag like `v1.0.0` is pushed. See
[release.yml](.github/workflows/release.yml).

## Support us

[Buy us a coffee](https://ko-fi.com/novexplay)

## The small print

This is a fan-made tool. It isn't made by, affiliated with or endorsed by Kefir or ROB RUN.
Use it at your own risk.

Released under the [MIT license](LICENSE). © 2026 novexplay.com
