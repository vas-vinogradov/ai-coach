# Local Development

This project uses Windows PowerShell scripts in `scripts/` to manage the local Roadmap80Coach development environment.

Expected ports:

- API: `5000`
- Web: `5001`
- PostgreSQL: Docker Compose service from `docker-compose.yml`

## Start

From the repository root:

```powershell
.\scripts\start-dev.ps1
```

This starts PostgreSQL with Docker Compose if needed, starts the API on `http://0.0.0.0:5000`, starts the Blazor Web app on `http://0.0.0.0:5001`, and opens API and Web in separate PowerShell windows.

Local PC URLs:

- API: `http://localhost:5000`
- Web: `http://localhost:5001`

## Stop

Stop API and Web, leaving PostgreSQL running:

```powershell
.\scripts\stop-dev.ps1
```

Stop API, Web, and Docker Compose:

```powershell
.\scripts\stop-dev.ps1 -StopDocker
```

## Restart

```powershell
.\scripts\restart-dev.ps1
```

This runs `stop-dev.ps1` and then `start-dev.ps1`.

## Status

```powershell
.\scripts\status-dev.ps1
```

Status output includes Docker status, PostgreSQL container status, API and Web status, listeners on ports `5000` and `5001`, Tailscale IPv4, and URLs to open locally or from another Tailscale device.

## iPhone Access

Make sure the iPhone is connected to the same Tailscale tailnet.

Run:

```powershell
.\scripts\status-dev.ps1
```

Open the Tailnet Web URL printed by the script, usually:

```text
http://<tailscale-ip>:5001
```

The API is available at:

```text
http://<tailscale-ip>:5000
```

## Another PC Access

Make sure the other PC is connected to the same Tailscale tailnet, then open the Tailnet Web URL from `status-dev.ps1`:

```text
http://<tailscale-ip>:5001
```

## Troubleshooting

Docker daemon unavailable:

- Start Docker Desktop.
- Run `docker info` to confirm the daemon is reachable.
- Retry `.\scripts\start-dev.ps1`.

PostgreSQL not running:

- Run `docker compose up -d postgres`.
- Check `docker ps`.
- Run `.\scripts\status-dev.ps1`.

API or Web port already in use:

- Run `.\scripts\status-dev.ps1` to see listeners.
- Run `.\scripts\stop-dev.ps1`.
- If a non-script process owns the port, close that process or choose not to run the dev environment until the port is free.

Tailscale IP unavailable:

- Start Tailscale.
- Confirm the PC is signed in.
- Run `tailscale ip -4`.

Web app cannot reach API:

- Confirm the API is running at `http://localhost:5000`.
- Confirm the Web app was started by `start-dev.ps1`, which sets `CoachApi__BaseUrl` to `http://localhost:5000`.

PowerShell script execution blocked:

- Run the scripts from a PowerShell session where local scripts are allowed, or invoke with:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\start-dev.ps1
```

## Assumptions

- Development is run on Windows PowerShell.
- Docker Desktop is installed and provides Docker Compose.
- .NET is available on `PATH`, or installed under `%USERPROFILE%\.dotnet`.
- Tailscale is optional, but required for iPhone or other tailnet device access.
