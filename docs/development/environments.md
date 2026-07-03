# Roadmap80 Local Environments

Roadmap80Coach has two local profiles:

- `Development` uses PostgreSQL database `roadmap80_dev`.
- `Personal` uses PostgreSQL database `roadmap80_personal`.

Both profiles use the same local ports:

- API: `http://localhost:5000`
- Web: `http://localhost:5001`

Because the ports are shared, stop the current profile before switching.

## Development

Use Development for Codex work, smoke tests, Playwright UI tests, and test data.

```powershell
.\scripts\start-dev.ps1
```

This script:

- Starts Docker/PostgreSQL if needed.
- Ensures `roadmap80_dev` exists.
- Applies EF migrations to `roadmap80_dev`.
- Starts API/Web with `Roadmap80:Environment=Development`.
- Enables the cleanup endpoint:

```http
POST /api/dev/cleanup/non-real-data
```

## Personal

Use Personal for real daily logging.

```powershell
.\scripts\stop-dev.ps1
.\scripts\start-personal.ps1
```

This script:

- Starts Docker/PostgreSQL if needed.
- Ensures `roadmap80_personal` exists.
- Applies EF migrations to `roadmap80_personal`.
- Starts API/Web with `Roadmap80:Environment=Personal`.
- Does not reset or clean personal data.
- Does not expose the development cleanup endpoint.

## Personal Backups

Backups only target `roadmap80_personal`. Development is never backed up by default.

Create a timestamped backup without stopping the app:

```powershell
.\scripts\backup-personal.ps1
```

Backups are written to:

```text
backups/personal/
```

List available backups:

```powershell
.\scripts\list-backups.ps1
```

Restore a selected backup:

```powershell
.\scripts\restore-personal.ps1 `
  -Backup roadmap80_personal_YYYYMMDD-HHMMSS.dump `
  -ConfirmText "restore personal database"
```

Restore replaces the current `roadmap80_personal` database. It refuses to run without the exact confirmation text. If Personal is currently running, the restore script stops the local API/Web windows first to avoid active database connections.

## Status

```powershell
.\scripts\status-env.ps1
```

This shows:

- Last started profile.
- Running API environment/database, if available.
- API/Web listener status.
- Expected database names.

## UI Badge

The Web UI shows a small badge:

- `DEV` for Development.
- `PERSONAL` for Personal.

## Smoke Tests

Playwright smoke tests must run only against Development:

```powershell
.\scripts\start-dev.ps1
.\scripts\test-ui.ps1
```

`test-ui.ps1` refuses to run unless the API reports:

- Environment: `Development`
- Database: `roadmap80_dev`

## Cleanup Safety

Cleanup is Development-only. In Personal, this route is not mapped:

```http
POST /api/dev/cleanup/non-real-data
```

Personal data should be corrected through normal edit/delete behavior, not development cleanup.
