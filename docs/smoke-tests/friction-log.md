# Friction Log Smoke Test

Expected ports:

- API: `http://localhost:5000`
- Web: `http://localhost:5001`

## Start Development

```powershell
.\scripts\start-dev.ps1
```

## Chat Logging

In Chat, send one of:

```text
Friction: editing meals takes too many taps
Bug: pending proposal stayed after confirm
Idea: water should be one tap
```

Expected:

- A `log_friction` proposal appears.
- Confirming the proposal creates a friction log.
- The item appears in the `Dev/Friction` tab.
- The item does not appear in the Recent health timeline.

## API Checks

```powershell
Invoke-RestMethod http://localhost:5000/api/friction/open?limit=20
Invoke-RestMethod http://localhost:5000/api/entries/recent?limit=50
```

Expected:

- `/api/friction/open` includes open friction items.
- `/api/entries/recent` does not include friction items.

## Notes

Friction logs are product feedback, not health logs. They use their own `friction_logs` table and support:

- `friction`
- `bug`
- `idea`

Statuses are stored as `open`, `fixed`, or `ignored`; new chat-created items start as `open`.
