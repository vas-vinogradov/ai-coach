# Weight Log Smoke Test

Date: 2026-06-28

Scope: Existing weight logging slice only (no new features).

## Environment

- PostgreSQL: Docker Compose service `postgres` running
- API base URL for raw-input spine verification: `http://localhost:5012`
- User ID used: `55555555-5555-5555-5555-555555555555`

## Test Flow and Results

1. Start Postgres if needed
- Command: `docker compose up -d`
- Result: Pass (`roadmap80coach-postgres` running)

2. Start API
- Started a dedicated instance on `http://localhost:5012`.
- Startup log showed: `Now listening on: http://localhost:5012`.
- Result: Pass

3. Send chat message: "Log weight 97.1 kg this morning."
- Request:
```http
POST /api/chat/messages HTTP/1.1
Host: localhost:5012
Content-Type: application/json

{"userId":"55555555-5555-5555-5555-555555555555","message":"Log weight 97.1 kg this morning."}
```
- Response:
```json
{
  "assistantMessage": "I parsed a weight log. Confirm to commit it.",
  "proposal": {
    "proposalId": "0bcbeb65-a1eb-465f-bfa3-ba4c37ef750f",
    "toolName": "log_weight",
    "payloadJson": "{\"measuredAtUtc\":\"2026-06-29T01:53:20.5481469+00:00\",\"enteredValue\":97.1,\"enteredUnit\":\"kg\",\"weightKg\":97.1}",
    "confidence": 0.90,
    "status": "Proposed"
  }
}
```
- Result: Pass

4. Verify raw input and command proposal created
- SQL check: count raw input rows, proposal rows, and proposal/raw-input join rows for the smoke-test user.
- Observed: `1|1|1`
- Result: Pass

5. Verify no row inserted into `weight_logs` before confirmation
- SQL check: `SELECT COUNT(*) FROM weight_logs WHERE user_id = <smoke-test-user>;`
- Observed: `0`
- Result: Pass

6. Confirm proposal
- Request:
```http
POST /api/command-proposals/0bcbeb65-a1eb-465f-bfa3-ba4c37ef750f/confirm HTTP/1.1
Host: localhost:5012
Content-Type: application/json

{"userId":"55555555-5555-5555-5555-555555555555"}
```
- Response:
```json
{"message":"Weight entry committed."}
```
- Result: Pass

7. Verify exactly one row inserted into `weight_logs`
- SQL check: `SELECT COUNT(*) FROM weight_logs WHERE user_id = <smoke-test-user>;`
- Observed: `1`
- Result: Pass

8. Verify `weight_kg = 97.1`, `entered_value = 97.1`, `entered_unit = kg`
- Verification query:
```sql
SELECT weight_kg::text, entered_value::text, entered_unit
FROM weight_logs
WHERE user_id = <smoke-test-user>
LIMIT 1;
```
- Observed output: `97.100|97.100|kg`
- Result: Pass

## Final Outcome

Smoke test passed for the existing weight logging slice:
- Raw input is created from chat input
- Command proposal links to `raw_input_id`
- Proposal is created from chat input
- No write occurs before confirmation
- Confirmation commits exactly one `weight_logs` row
- Stored values match expected canonical/provenance values

## Captured API Examples (Final Run)

Request JSON to `POST /api/chat/messages`:
```json
{"userId":"55555555-5555-5555-5555-555555555555","message":"Log weight 97.1 kg this morning."}
```

Response JSON from `POST /api/chat/messages`:
```json
{"assistantMessage":"I parsed a weight log. Confirm to commit it.","proposal":{"proposalId":"0bcbeb65-a1eb-465f-bfa3-ba4c37ef750f","toolName":"log_weight","payloadJson":"{\"measuredAtUtc\":\"2026-06-29T01:53:20.5481469+00:00\",\"enteredValue\":97.1,\"enteredUnit\":\"kg\",\"weightKg\":97.1}","confidence":0.90,"status":"Proposed"}}
```

Request JSON to `POST /api/command-proposals/{proposalId}/confirm`:
```json
{"userId":"55555555-5555-5555-5555-555555555555"}
```

Response JSON from confirm endpoint:
```json
{"message":"Weight entry committed."}
```

DB verification summary from final run:
```text
Raw input count: 1
Proposal count: 1
proposal raw_input join count: 1
weight_logs before confirm: 0
weight_logs after confirm: 1
verified values (weight_kg|entered_value|entered_unit): 97.100|97.100|kg
```
