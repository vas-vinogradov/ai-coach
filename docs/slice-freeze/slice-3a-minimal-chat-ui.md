# Slice 3A Freeze: Minimal Chat UI

Date: 2026-06-29
Status Owner: Roadmap80 Coach MVP

## 1. Scope Completed

Slice 3A adds a minimal Blazor home page for existing backend flows.

Implemented UI behavior:
- Send text chat messages to `POST /api/chat/messages`.
- Display assistant responses.
- Display command proposal cards for `log_weight` and `log_run`.
- Confirm proposals through the existing confirm endpoint.
- Reject proposals locally by dismissing the card.
- Upload image evidence through `POST /api/raw-inputs/image-run-evidence`.
- Display raw input and attachment metadata returned by the API.
- Enter manual run values for uploaded image evidence.
- Create a manual/stub run proposal through the existing image-evidence endpoint.
- Confirm manual/stub run proposals through the existing confirm endpoint.

Out of scope:
- AI/OpenAI calls
- OCR
- vision
- memory
- weekly summary
- dashboards
- bundles
- new domain logging types

## 2. Architecture Seams Preserved

- UI calls existing API endpoints only.
- No domain behavior moved into the Blazor app.
- Text chat still goes through planner, proposal, confirmation, and deterministic tool commit.
- Image evidence still goes through raw input attachment metadata, manual/stub proposal, confirmation, and deterministic tool commit.
- Reject is local UI dismissal because no backend reject endpoint exists in the current approved API surface.

## 3. Test Status

Automated test status: Pass.

Checks:
- `dotnet build`: passed with 0 warnings and 0 errors.
- `dotnet test`: passed, 11 tests.

## 4. Smoke Test Status

Manual UI smoke status: Pass.

Reference:
- `docs/smoke-tests/minimal-chat-ui.md`

Completed manual UI smoke:
- Log weight from chat.
- Log run from chat.
- Upload image evidence.
- Display raw input and attachment metadata.
- Create manual/stub run proposal.
- Confirm proposal.

Browser verification:
- Viewport: `390x844`.
- Final active proposal card count: `0`.

## 5. Known Limitations

- UI is intentionally minimal.
- No backend reject endpoint exists yet.
- Manual/stub image flow requires typing run values.
- No image preview is implemented.
- No dashboard or history view is implemented.
- No iPhone-specific install testing has been recorded yet.

## 6. Final Freeze Decision

Final decision: Frozen

Freeze criteria check:
- Build: Pass
- Tests: Pass
- Manual UI smoke: Pass

Slice 3A is frozen. The UI exposes the already-approved backend flows without adding new domain capabilities.
