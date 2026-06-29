# Run Log Text Smoke Test

Date: 2026-06-28

Scope: Slice 2A text-based run logging only.

Out of scope:
- image upload
- attachments
- bundles
- AI/OpenAI calls
- memory
- dashboards
- weekly summary

## Environment

- PostgreSQL: Docker Compose service `postgres` running
- API base URL: `http://localhost:5013`
- Text run user ID: `66666666-6666-6666-6666-666666666666`
- Clock/metric run user ID: `77777777-7777-7777-7777-777777777777`

## Test Flow and Results

1. Start PostgreSQL
- Command: `docker compose up -d`
- Result: Pass (`roadmap80coach-postgres` running)

2. Apply migrations
- Command: `dotnet ef database update --project src/Roadmap80Coach.Infrastructure --startup-project src/Roadmap80Coach.Api`
- Result: Pass
- Applied migration: `20260629021516_AddRunLogRowProvenance`

3. Start API
- Started a dedicated instance on `http://localhost:5013`
- Startup log showed: `Now listening on: http://localhost:5013`
- Result: Pass

4. Send text run message
- Message: `Log run 5 miles in 55 minutes`
- Response:
```json
{"assistantMessage":"I parsed a run log. Confirm to commit it.","proposal":{"proposalId":"3fabcad7-60ac-41a2-93e3-59860115c943","toolName":"log_run","payloadJson":"{\"distanceM\":8047,\"durationS\":3300,\"enteredDistance\":5,\"enteredDistanceUnit\":\"mi\",\"enteredDuration\":\"in 55 minutes\",\"startedAtUtc\":\"2026-06-29T02:17:33.1314385+00:00\",\"avgHr\":null,\"maxHr\":null,\"rpe\":null,\"notes\":null,\"source\":\"chat\",\"inferredFrom\":\"rule_based_text\",\"confidence\":0.90}","confidence":0.90,"status":"Proposed"}}
```
- Result: Pass

5. Verify raw input, proposal link, and no write before confirmation
- SQL check: raw input count, proposal count, proposal/raw-input join count, run log count for the smoke-test user.
- Observed: `1|1|1|0`
- Result: Pass

6. Confirm proposal
- Response:
```json
{"message":"Run entry committed."}
```
- Result: Pass

7. Verify committed run row
- SQL check: count, distance, duration, entered fields, source, inferred_from, confidence.
- Observed: `1|8047|3300|5.000|mi|in 55 minutes|chat|rule_based_text|0.9000`
- Result: Pass

8. Verify clock duration and HR/RPE example
- Message: `Ran 10.01 miles 2:17:08 avg HR 138 RPE 5`
- Proposal payload included:
```json
{"distanceM":16110,"durationS":8228,"enteredDistance":10.01,"enteredDistanceUnit":"mi","enteredDuration":"2:17:08","avgHr":138,"rpe":5,"source":"chat","inferredFrom":"rule_based_text","confidence":0.90}
```
- Confirm response:
```json
{"message":"Run entry committed."}
```
- DB verification observed: `1|16110|8228|138|5`
- Result: Pass

## Final Outcome

Smoke test passed for Slice 2A:
- Chat creates `raw_inputs` rows.
- Run proposals link to `raw_input_id`.
- Proposal creation does not write to `run_logs`.
- Confirmation commits exactly one `run_logs` row.
- Miles convert to meters.
- Text and clock durations convert to seconds.
- Row-level provenance is persisted: `source`, `inferred_from`, `confidence`.
