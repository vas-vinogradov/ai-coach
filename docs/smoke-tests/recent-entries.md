# Recent Entries Smoke Test

Date: 2026-06-29

Scope: Read-only recent committed entries list.

Out of scope:
- editing
- deleting
- dashboards
- summaries
- analytics

## Environment

- API base URL: `http://localhost:5016`
- Web base URL: `http://localhost:5017`
- Web API configuration: `CoachApi__BaseUrl=http://localhost:5016`

## Smoke Steps

1. Start API on `http://localhost:5016`.
2. Start Web on `http://localhost:5017` with `CoachApi__BaseUrl=http://localhost:5016`.
3. Confirm at least one log through chat, such as `Log weight 96.1`.
4. Call `GET /api/entries/recent?limit=50`.
5. Verify the response contains unified entries with:
   - `id`
   - `entryType`
   - `occurredAt`
   - `title`
   - `subtitle`
   - `source`
6. Open the Web app.
7. Tap `Recent`.
8. Verify recent entries load.
9. Tap `Refresh`.
10. Verify entries reload without writing or changing data.

## Verification Evidence

Status: Pass.

Automated checks:
- `dotnet build`: passed with 0 warnings and 0 errors.
- `dotnet test`: passed, 19 tests.

API check:
- `GET /api/entries/recent?limit=3`: returned unified entries across committed logs with `id`, `entryType`, `occurredAt`, `title`, `subtitle`, and `source`.
- Response ordering was newest first.

UI checks:
- Confirmed `Log weight 96.1` through Chat.
- Opened `Recent`.
- Latest entry appeared as `Weight 96.1 kg`.
- `Refresh` reloaded the list.
- No edit/delete/write controls were present in Recent.
