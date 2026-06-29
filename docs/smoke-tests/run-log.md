# Run Log Smoke Test

Date: 2026-06-28

Scope: Slice 2 run logging from chat only.

## Environment

- PostgreSQL: Docker Compose service `postgres` running
- API base URL: `http://localhost:5002`
- User ID used: `22222222-2222-2222-2222-222222222222`

## Test Flow and Results

1. Start Postgres if needed
- Command: `docker compose up -d`
- Result: Pass

2. Start API
- Command: `dotnet run --project src/Roadmap80Coach.Api --urls http://localhost:5002`
- Result: Pass (`Now listening on: http://localhost:5002`)

3. Send chat message
- Message: `Log run 5 miles in 55 minutes`
- Request:
```http
POST /api/chat/messages HTTP/1.1
Host: localhost:5002
Content-Type: application/json

{"userId":"22222222-2222-2222-2222-222222222222","message":"Log run 5 miles in 55 minutes"}
```
- Response:
```json
{
  "assistantMessage": "I parsed a run log. Confirm to commit it.",
  "proposal": {
    "proposalId": "5fcd42b2-de72-41c2-bc36-ccc624b82104",
    "toolName": "log_run",
    "payloadJson": "{\"distanceM\":8047,\"durationS\":3300,\"enteredDistance\":5,\"enteredDistanceUnit\":\"mi\",\"enteredDuration\":\"in 55 minutes\",\"startedAtUtc\":\"2026-06-29T00:19:25.1014931+00:00\",\"avgHr\":null,\"maxHr\":null,\"rpe\":null,\"notes\":null}",
    "confidence": 0.90,
    "status": "Proposed"
  }
}
```
- Result: Pass

4. Verify proposal exists
- SQL check: `SELECT COUNT(*) FROM command_proposals;`
- Observed: `1`
- Result: Pass

5. Verify no row inserted before confirmation
- SQL check: `SELECT COUNT(*) FROM run_logs;`
- Observed: `0`
- Result: Pass

6. Confirm proposal
- Request:
```http
POST /api/command-proposals/5fcd42b2-de72-41c2-bc36-ccc624b82104/confirm HTTP/1.1
Host: localhost:5002
Content-Type: application/json

{"userId":"22222222-2222-2222-2222-222222222222"}
```
- Response:
```json
{"message":"Run entry committed."}
```
- Result: Pass

7. Verify one row inserted
- SQL check: `SELECT COUNT(*) FROM run_logs;`
- Observed: `1`
- Result: Pass

8. Verify conversions and provenance fields
- SQL check:
```sql
SELECT distance_m, duration_s, entered_distance::text, entered_distance_unit, entered_duration
FROM run_logs
LIMIT 1;
```
- Observed output: `8047|3300|5.000|mi|in 55 minutes`
- Result: Pass

## Final Outcome

Smoke test passed for Slice 2 run logging:
- Proposal created from chat
- No write before confirm
- Confirm commits exactly one `run_logs` row
- Distance and duration conversions are correct for this sample
- Provenance fields persisted
