# Pending Proposals Smoke Test

Date: 2026-06-29

Scope: Persistent display of uncommitted command proposals.

Out of scope:
- editing proposal payloads
- analytics
- memory
- streaming
- multi-user behavior

## Environment

- API base URL: `http://localhost:5016`
- Web base URL: `http://localhost:5017`
- Web API configuration: `CoachApi__BaseUrl=http://localhost:5016`

## Smoke Steps

1. Start API on `http://localhost:5016`.
2. Start Web on `http://localhost:5017` with `CoachApi__BaseUrl=http://localhost:5016`.
3. Open the Web app.
4. Send `Log weight 96.1`.
5. Verify a `Weight log` proposal card appears.
6. Reload the Web app.
7. Verify the pending proposal card still appears.
8. Confirm the proposal.
9. Reload the Web app.
10. Verify the confirmed proposal no longer appears.
11. Repeat with a new proposal and reject it.
12. Reload the Web app and verify the rejected proposal no longer appears.

## Verification Evidence

Status: Pass.

Checks:
- `dotnet build`: passed with 0 warnings and 0 errors.
- `dotnet test`: passed, 25 tests.
- UI smoke: passed.

UI evidence:
- Created a unique weight proposal.
- Reloaded the app and verified the proposal still appeared.
- Confirmed it and verified the card was removed.
- Reloaded the app and verified the confirmed proposal no longer appeared.
- Created another unique weight proposal.
- Reloaded the app and verified the proposal still appeared.
- Rejected it and verified the card was removed.
- Reloaded the app and verified the rejected proposal no longer appeared.
