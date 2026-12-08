# Rob Run Raid Alerts — Claude Working Notes

## Project summary
Standalone Windows WPF .NET 8 tray app. Captures ROB RUN game chat via GDI OCR,
detects alerts by pixel colour, posts to Discord. No server or login.
Solution: `RobRunRaidAlerts.sln`. Formerly "ROB RUN Alert Relay", "Alarm Relay", then
"Rob Run Alerts" (renamed 2026-12-07); `AppSettings.DataDir` moves an old
`%LOCALAPPDATA%\RobRunAlerts`, `RobRunAlarmRelay` or `RobRunAlertRelay` folder to
`RobRunRaidAlerts` on first launch.
GitHub: https://github.com/NovexPlay/RobRunAlerts
Version: `<Version>` in the .csproj (1.0.0-beta.1); release builds take it from the `v*` tag.
`UpdateChecker` reads GitHub `releases/latest` at startup and daily, and shows
"Update available" in the status bar (notify only, no auto-install).
Donate link ("☕ Buy us a coffee", status bar) → https://ko-fi.com/novexplay (`MainViewModel.DonateUrlValue`; hidden if empty). Only place in the app, by the user's choice: no popups, no Discord-message footer.
UI name for the Alert type is "Raid Alerts" (Settings row, Detections badge via
`DetectionRecord.EventTypeDisplay`, Setup page, test message); the enum stays `EventType.Alert`.
Conflict channel is hidden (Collapsed) in Settings and Setup and ignored by `IsConfigured`
and Test Discord (user, 2026-12-08); its code and settings are kept for later.
Users unzip to Downloads or Documents, not Program Files, so tessdata next to the exe is fine.
Credit link at the far right of the bottom status bar: "by novexplay.com" → https://novexplay.com

---

## Tesseract setup

OCR uses Tesseract. The NuGet package includes the native x64 DLLs automatically.

**End users:** `eng.traineddata` is downloaded automatically on first launch via
`TessDataDownloadWindow`. No manual step required.

**Developers (first build on a new machine):** either run the app once to trigger
the auto-download, or download manually from the repo root:
```powershell
New-Item -ItemType Directory -Force -Path "RobRunRaidAlerts\tessdata"
Invoke-WebRequest `
  -Uri "https://github.com/tesseract-ocr/tessdata_best/raw/main/eng.traineddata" `
  -OutFile "RobRunRaidAlerts\tessdata\eng.traineddata"
```

The file is gitignored. Source: `tessdata_best` for maximum accuracy.

### OCR preprocessing / debugging
Chat text is drawn straight over the game world (no backing box) with a drop shadow.
Yellow ≈ RGB(235,185,50); timestamps are grey ≈ RGB(200,193,188) — the same colour
as bright scenery, so grey cannot be keyed on colour alone.
`TesseractOcrEngine` therefore: keys on the pass colour (red/yellow), finds text-line
bands from that colour (rejecting narrow blobs: icons, window frames), and accepts grey
ink only in the timestamp column left of each line. Each line is OCR'd separately
(PSM SingleLine). Reproduce offline: crop the in-game captures in `tests/fixtures/real/` to the capture region
and run the same steps with the `tesseract` CLI before changing thresholds.

To see what Tesseract actually receives: the **Debug** switch in the OCR Debug panel
(`AppSettings.SaveOcrCaptures`: off on first launch, then remembered — user, 2026-12-08) records the OCR Debug log and
writes captures — in the background, whether or not the tab is open. While off, nothing
is logged. "Clear log" empties the window; "Delete captures" (second click within 4 s
confirms) deletes the capture files. Captures go to
`%LOCALAPPDATA%\RobRunRaidAlerts\ocr-captures\`: `{yyyyMMdd-HHmmss-fff}.png`
(captured strip), `.ocr.png` (preprocessed image), `.txt` (result). Saved only when the
text read changes; newest 1000 captures kept. The time in the file name matches the
per-read timestamps in OCR Debug. Ask for these files before tuning thresholds — do
not tune blind.

---

## Before making any change

**Read the relevant file first.** Do not edit from memory or from a prior-session summary.
Summaries lose exact strings, indentation, and resource key names — edits made without
reading the current file will conflict or corrupt the XAML.

**After every push, verify it succeeded.** The remote can have commits that require a
rebase. Always check the push exit code; if rejected, `git pull --rebase && git push`.

**Settings persist across rebuilds.** `%LOCALAPPDATA%\RobRunRaidAlerts\settings.json`
stores all AppSettings values including capture region. Changing defaults in code has no
effect for users who already have a settings file. Use a migration block in
`AppSettings.Load()` keyed on the old value, as already done for the capture region.

---

## WPF pitfalls (each one caused a bug here)

### ARGB colour format
WPF uses `#AARRGGBB` (alpha first). CSS uses `#RRGGBBAA` (alpha last).
Writing `#00E58412` in WPF means alpha=0x00 (fully transparent), not alpha=0x12.
Every semi-transparent colour must have the alpha byte **first**.

Correct: `#1200E584` (alpha=0x12, colour=#00E584)
Wrong:   `#00E58412` (alpha=0x00, invisible)

### ScrollBar is not styled by styling ScrollViewer
When dark-theming a WPF window, `ScrollViewer` does not propagate theme to its
child `ScrollBar`. An explicit `Style TargetType="ScrollBar"` with a custom
`ControlTemplate` must be added to `Window.Resources` to replace system chrome.
This applies to: `ScrollViewer`, `ListBox`, `ListView`, `TextBox` (multi-line),
`ComboBox` dropdown — all use `ScrollBar` internally.

### SystemColors bleed-through
Even with a fully custom `ListBoxItem` ControlTemplate, Windows system selection
colours (yellow/gold highlight) can bleed through if semi-transparent backgrounds
resolve to transparent (see ARGB bug above). Always add these to `Window.Resources`:
```xml
<SolidColorBrush x:Key="{x:Static SystemColors.HighlightBrushKey}" Color="#1C2333"/>
<SolidColorBrush x:Key="{x:Static SystemColors.HighlightTextBrushKey}" Color="#E6EDF3"/>
<SolidColorBrush x:Key="{x:Static SystemColors.InactiveSelectionHighlightBrushKey}" Color="#161B22"/>
<SolidColorBrush x:Key="{x:Static SystemColors.InactiveSelectionHighlightTextBrushKey}" Color="#8B949E"/>
```

### C# record ToString() in ComboBox
A custom `ComboBox` ControlTemplate that uses `ContentPresenter` bound to
`SelectionBoxItem` calls `ToString()` on the selected item for the header display —
`DisplayMemberPath` is ignored. Any record used as a ComboBox item must override
`ToString()` explicitly if the default `TypeName { Prop = ... }` output is unwanted.

### Records as ComboBox items: refreshing doesn't fire SelectionChanged
Records compare by value. Replacing a ComboBox's `ItemsSource` with freshly loaded
records keeps an equal item selected and `SelectionChanged` never fires, so anything
loaded from that handler (e.g. a server's channels) silently goes stale. After a
refresh, load dependent data explicitly (`LoadServers_Click` → `LoadChannelsAsync`).

### Icons
Red alarm siren. `Assets/app.ico` (exe + windows, 16–256 px), `Assets/tray.ico`
(simplified, no rays — rays blur at tray size), `Assets/logo.png` (sidebar, 64 px).
Each size range has its own SVG in `Assets/src/`; render with a browser (ImageMagick's
built-in SVG renderer draws strokes wrong) and rebuild the .ico from the PNGs.

### Async [RelayCommand] disables its button while running
CommunityToolkit makes an `async Task` command an `AsyncRelayCommand` that blocks
re-entry, so its button is disabled until the method returns. Never `await` a wait
inside a command that expects another click (e.g. confirm-by-second-click): use a sync
command and a `DispatcherTimer`, as `DeleteCaptures` does.

### Layout and colours (2026-12-08)
Sidebar (232 px): logo, main nav (Detections, OCR Debug), and Setup guide + Settings at the
bottom. Nav items are RadioButtons (`NavItem` style, `Tag` = icon geometry from the `Ico*`
resources) handled by `Nav_Checked`; `PageTitle` in the top bar shows the page name.
The panel button next to the logo collapses the sidebar to icons only (68 px;
`MainViewModel.IsSidebarExpanded`, saved as `AppSettings.SidebarCollapsed`).
Detections has a compact status strip: "Chat Capture" and "Discord Alerts", each a title + status pill only (no hint text, no buttons; user, 2026-12-08). The Discord pill
says "Configured", not "ready": it only means a token and channel are set (user, 2026-12-08).
Pages are rounded cards (`Card` style) with a yellow icon tile (`IconTile`). Palette is
listed at the top of MainWindow.xaml: near-black greys, yellow accent #FACC15, green
#22C55E for success, red #EF4444 for Raid Alerts. The release `--selftest` builds the
window and lays out every page (`MainWindow.SelfTestLayout`), so XAML errors fail CI.

### Title bar
The native title bar is kept and darkened by `DarkTitleBar.Apply(window)` (DWM
attributes; Win11 also gets exact colours). Call it in every window's
`OnSourceInitialized`/`SourceInitialized`. Don't replace it with a custom-drawn chrome.

### UI copy must stay in sync with behaviour
When a UI feature is removed (e.g. a Save button replaced by auto-save), audit
all instructional text in the Setup panel and elsewhere for stale references.

---

## Capture and line detection — rules and calibration

Red and yellow system text is read in one combined pass; colour separates the letters
from the scenery, and each line also records whether it is mostly red (`OcrLine.IsRed`,
majority of its stroke pixels; `ConfirmedLine.IsRed` = majority of reads).

### Capture region
Chat box is in the **bottom-left** of the game window.
Calibrated values (4K, ROB RUN as of 2026-12):
```
ChatLeft   = 0.0191 ChatTop    = 0.7051
ChatWidth  = 0.2308 ChatHeight = 0.1274
```
= 886×275 px at 4K (x 73–959, y 1523–1798). Chat shows at most 6 lines; the region
fits them with ~8–9 px margins on left/top/bottom — that is the minimum (drop shadow,
and a line touching the edge is discarded). With a party member bar showing, the chat
sits ~113 px higher and its top lines fall outside; acceptable because new messages
always appear on the bottom line. Earlier default regions are migrated in
`AppSettings.Load()`.
If the region needs recalibrating: **ask for a screenshot first**. Do not guess.
The old value `top=0.38` was capturing the minimap, not the chat.

### Line finding (floor tiles)
Thin diagonal scenery edges (e.g. floor tiles, with chromatic aberration) pass the
yellow key. `FindLines` only counts "stroke" pixels (horizontal run ≥ 3 px, ≥ 6 per
row) — otherwise one edge crossing the gap between lines merges two lines into one
band. A column counts toward a line's extent only with ≥ 3 stacked stroke pixels — a
thin, shallow line (wall crack) passes the run filter and otherwise drags the line's
start over its timestamp, deleting it. Coloured ink is clipped to the text's own extent.
Wrapped-message joining uses `TextLine.HasTimestamp` (grey pixels in the timestamp
column ≥ 8 × line height; real timestamps ~470–650 px, "Chat" lines ≤ ~70), never the
OCR text — a misread timestamp once joined two separate messages. Regression captures live in
`tests/fixtures/real/` (local only, gitignored — never commit in-game captures; `screenshots/`
is for screenshots of the program) (`*.png` = exact engine input at the region in force when saved; re-crop
older ones to the current region before testing). Every line must read exactly.

### What is sent to Discord — user-defined rules only
`MessageClassifier` is the **only** path to Discord. Rules set by the user
(2026-12-07, exact alert text not yet known): **any red line → Alert**, and **any line
with a word starting "raid" → Alert**. Nothing else is sent (conflict messages are
not defined yet). Only lines that pass the chat-format gate (`HH:MM …` or `… Chat`)
are classified, so red scenery/noise isn't sent. Change rules only on the user's
instruction — never infer them from OCR Debug output.
The Discord message format (`MessageFormatter`, header "🚨 **ROB RUN — ALERT**" + time +
quoted line) was confirmed by the user on 2026-12-08: keep it as is.

---

## CPU and memory
- Tesseract is the main CPU cost. `TesseractOcrEngine` keeps the previous capture's lines
  (ink rows → text); a line whose ink is pixel-identical reuses that read instead of
  being OCR'd again (same input, same output). Keep this when changing preprocessing.
- The process runs at BelowNormal priority (`App.OnStartup`) so the game always wins.
- `WindowsCaptureService` keeps its GDI DCs/bitmaps between captures (rebuilt only on a
  size change; locked against Dispose). The pixel array is new each capture because the
  frame is handed on to OCR and saved captures.
- `GameWindowFound` is raised only when the value changes.
- The tessdata_best model is most of the memory (~100 MB+). tessdata_fast would use less
  but reads worse; don't switch without testing against `tests/fixtures/real/`.

## OCR Debug — what to show

OCR Debug is a user-facing diagnostic tool, not a developer log.
- Show: actual text the OCR engine returned (≥10 chars)
- Each chat line is OCR'd separately (PSM SingleLine) and confirmed across captures by
  `LineConsensus` (reads paired with tracked lines closest-first): 2 identical reads → confirmed; 3 differing reads →
  per-character majority vote; line leaves screen after 2 reads → best-confidence read.
  Reads match a tracked line at ≥80% similarity (letters/digits); same text at a
  different HH:MM minute is a new event. Confirmed lines are remembered 10 min.
- OCR Debug shows each confirmed line once, followed by every raw read on its own
  line prefixed with its capture time (the user wants these for comparison). No
  `duplicate:` entries.
- Latency = 2–3 × `PollIntervalMs` (user setting, default 5 s).
- Show: `unreadable: <text>` when a confirmed line is neither `HH:MM <message>` nor
  `<Name> Chat` (never classified). `[Type] ` prefix only when a rule matched.
- Do not show: empty results, pixel counts, colour labels, internal state
- Logging diagnostic noise (e.g. `(no text)`, `(Y 14876px)`) requires user to ask
  for cleanup. Think before adding debug entries that will appear in production.

---

## Working rules

1. **Verify the push, not just the commit.** Committed-but-unpushed code once had the
   user rebuild against old code.
2. **Ask for a screenshot before guessing capture coordinates.** A guessed region once
   captured the minimap instead of the chat.
3. **No diagnostic noise in user-facing output** (OCR Debug, status bar) without a plan
   to remove it.
4. **After any dark-theme XAML change,** check every semi-transparent colour is
   `#AARRGGBB` and that a `ScrollBar` style exists (see WPF pitfalls).
5. **Pair every settings default change with a migration** in `AppSettings.Load()`.
6. **Never commit in-game captures** (they show other players' names) or anything from
   `%LOCALAPPDATA%\RobRunRaidAlerts` (bot token).
