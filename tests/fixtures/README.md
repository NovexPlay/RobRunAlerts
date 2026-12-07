# Test Fixtures

Screenshots and expected-output files used to validate OCR and the event parser
without running the live game.

## Directory structure

```
fixtures/
├── synthetic/        # Artificially generated images for initial development
│   └── .gitkeep
└── real/             # Real in-game screenshots (gitignored — may contain private info)
```

The `real/` directory is in `.gitignore`. Add real screenshots there for local testing
only. Never commit real screenshots to the repository.

## Fixture format

Each fixture is a pair of files:

| File | Description |
|------|-------------|
| `<name>.png` | Screenshot of the chat region (cropped or full window) |
| `<name>.json` | Expected output: OCR text, event type, extracted fields |

### Expected-output schema

```json
{
  "label": "clan-raid-with-nickname",
  "expectedOcrText": "exact text OCR should produce",
  "expectedEventType": "clan",
  "expectedNickname": "PlayerName",
  "expectedLocation": "Forest",
  "notes": "Optional notes about OCR difficulty or edge cases"
}
```

For location events where the player is unknown:

```json
{
  "label": "location-raid-unknown-player",
  "expectedOcrText": "...",
  "expectedEventType": "location",
  "expectedNickname": null,
  "expectedLocation": null
}
```

## Adding synthetic fixtures

Until real screenshots are available, create synthetic fixtures by:

1. Taking a screenshot of a text editor showing a plausible notification message.
2. Setting `expectedOcrText` to exactly what you expect OCR to produce.
3. Marking `"synthetic": true` in the JSON.

Synthetic fixtures let the parser/classifier be developed and tested before Phase 1
(real screenshot capture) is complete.
