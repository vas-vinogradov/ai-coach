# Playwright UI Smoke Tests

The UI smoke tests run against an already-running local Roadmap80Coach dev stack.

Expected URLs:
- Web: `http://localhost:5001`
- API: `http://localhost:5000`

## Start the Dev Stack

```powershell
.\scripts\start-dev.ps1
```

## Run UI Smoke Tests

```powershell
.\scripts\test-ui.ps1
```

The script checks that Web/API are reachable, installs `tests/ui` dependencies if needed, ensures Playwright Chromium is installed, and runs the smoke suite.

## What Is Covered

- Log meal from Chat, confirm proposal, and verify it appears in Recent.
- Edit meal calories and verify Recent updates.
- Delete meal and verify it disappears from Recent.
- Log weight from Chat, confirm proposal, and verify it appears in Recent.
- Verify a pending proposal still appears after page reload.

## Optional URL Overrides

```powershell
$env:ROADMAP80_WEB_URL = "http://localhost:5001"
$env:ROADMAP80_API_URL = "http://localhost:5000"
.\scripts\test-ui.ps1
```

## Notes

- Tests use stable `data-testid` attributes in the Blazor UI.
- Tests are intentionally small and run serially to avoid fighting over the single local dev user.
- Tests delete/reject entries and proposals they create when the happy path completes.
