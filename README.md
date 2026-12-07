# Rob Run Alerts

Getting raided in ROB RUN while you're away from the screen is the worst. Rob Run Alerts
watches your game chat and posts raid alarms to your Discord server, so you or your crew
can get back in and do something about it.

It's free and open source, made by [novexplay.com](https://novexplay.com).

## How it works

You run it on the same PC you play ROB RUN on. Every few seconds it takes a screenshot of
the chat box, turns that into text, and if a line looks like an alarm it sends it to your
Discord channel through your own bot.

That's all it does. It doesn't read the game's memory or files, doesn't change anything in
the game and never presses keys for you. It only looks at what's already on your screen,
so it stays within Kefir's terms and conditions.

Right now it forwards any red system message and anything with "raid" in it (raid, raided,
raiding and so on). We're still collecting the exact wording of the different alarms, so
expect this to get smarter in future updates.

## Getting started

You'll need Windows 10 or 11 and a Discord server where you can add a bot.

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

Rob Run Alerts is free. If it's saved your base, you can
[buy us a coffee on Ko-fi](https://ko-fi.com/novexplay). It helps us keep it updated.

## The small print

This is a fan-made tool. It isn't made by, affiliated with or endorsed by Kefir or ROB RUN.
Use it at your own risk.

Released under the [MIT license](LICENSE). © 2026 novexplay.com
