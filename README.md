# ROB RUN Alert Relay

A Windows desktop companion that monitors the ROB RUN in-game chat via local OCR
and forwards raid alarm notifications to Discord channels selected by the player.

## Repository layout

```
rob-run-alert-relay/
├── apps/
│   ├── backend/          TypeScript API server + Discord bot (Node.js / Fastify)
│   └── windows-client/   C# WPF desktop application (Phase 2+, requires Windows)
├── packages/
│   └── event-contracts/  Shared TypeScript types (AlarmEvent, API contracts)
├── tests/
│   └── fixtures/         OCR/parser test images and expected-output JSON
├── docs/
│   ├── game-policy-review.md
│   └── capture-profiles.md
└── README.md
```

## Prerequisites

- Node.js 20+
- pnpm 9+
- A Discord application with a bot token (see `apps/backend/.env.example`)

No database required. User data is stored as JSON files in `DATA_DIR` (default `./data`).

## Quick start (backend)

```sh
pnpm install
cp apps/backend/.env.example apps/backend/.env
# edit apps/backend/.env with your Discord credentials
pnpm dev:backend
```

## Development phases

| Phase | Status | Description |
|-------|--------|-------------|
| 0 | ✅ Done | Game policy confirmed — not bannable |
| 1 | Pending | Real screenshot fixtures and capture profiles |
| 2 | In progress | Backend scaffold |
| 3 | Pending | Message parser and event model |
| 4 | Pending | Full Discord OAuth2 + bot routing |
| 5 | Pending | Windows desktop application |
| 6 | Pending | Release hardening |

See `rob-run-alert-plan.md` for the full specification.
