# Run Log Image Manual Stub Smoke Test

Date: 2026-06-28

Scope: Slice 2B image/evidence-based run logging with manual/stub extraction.

Out of scope:
- OCR
- vision AI
- automatic extraction
- dashboards
- memory
- weekly summary
- bundles
- field-level provenance

## Environment

- PostgreSQL: Docker Compose service `postgres` running
- API base URL: `http://localhost:5015`
- Image/manual-stub user ID: `cccccccc-cccc-cccc-cccc-cccccccccccc`
- Text-run regression user ID: `dddddddd-dddd-dddd-dddd-dddddddddddd`
- Weight regression user ID: `eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee`

## Test Flow and Results

1. Start PostgreSQL
- Command: `docker compose up -d`
- Result: Pass (`roadmap80coach-postgres` running)

2. Apply migrations
- Command: `dotnet ef database update --project src/Roadmap80Coach.Infrastructure --startup-project src/Roadmap80Coach.Api`
- Result: Pass
- Applied migrations:
  - `20260629024308_AddRawInputAttachments`
  - `20260629024431_RenameRawInputAttachmentSha256HashColumn`

3. Start API
- Started a dedicated instance on `http://localhost:5015`
- Startup log showed: `Now listening on: http://localhost:5015`
- Result: Pass

4. Upload image evidence
- Endpoint: `POST /api/raw-inputs/image-run-evidence`
- Form fields:
  - `userId=cccccccc-cccc-cccc-cccc-cccccccccccc`
  - `message=watch screenshot final`
  - file: `smoke-run-final.png`, `image/png`, 16 bytes
- Response status: `200`
- Response:
```json
{"rawInputId":"2fc501dc-5696-4052-99f7-aaca5f57707c","userId":"cccccccc-cccc-cccc-cccc-cccccccccccc","sourceType":"image_evidence","rawMessage":"watch screenshot final","correlationId":"db8f7135-c291-4d99-a5ee-bfb29a82d151","attachments":[{"attachmentId":"16fa3256-d27c-4657-bf3e-eaf1c7318bcc","attachmentType":"image","contentType":"image/png","originalFileName":"smoke-run-final.png","storageUri":"local://raw-input-attachments/2fc501dc-5696-4052-99f7-aaca5f57707c/16fa3256-d27c-4657-bf3e-eaf1c7318bcc-smoke-run-final.png","storageProvider":"local_dev","sizeBytes":16,"sha256Hash":"42eb69ec379e5a1308558dac560940d96ab5a0981bfc10b6df218611eacfba9a"}]}
```
- Result: Pass

5. Verify upload persistence and no proposal/run write
- DB verification observed: `1|1|0|0`
- Meaning: `raw_inputs=1`, `raw_input_attachments=1`, `command_proposals=0`, `run_logs=0`
- Local file check:
```text
storage/raw-input-attachments/2fc501dc-5696-4052-99f7-aaca5f57707c/16fa3256-d27c-4657-bf3e-eaf1c7318bcc-smoke-run-final.png exists: True
```
- Result: Pass

6. Create manual/stub run proposal
- Endpoint: `POST /api/raw-inputs/2fc501dc-5696-4052-99f7-aaca5f57707c/run-proposals/manual-stub`
- Request:
```json
{"userId":"cccccccc-cccc-cccc-cccc-cccccccccccc","distanceM":8047,"durationS":3300,"enteredDistance":5,"enteredDistanceUnit":"mi","enteredDuration":"manual from screenshot","startedAtUtc":null,"avgHr":null,"maxHr":null,"rpe":4,"notes":"manual stub"}
```
- Response:
```json
{"proposalId":"6a44084c-2c3c-49a9-8de0-7ebb251d1eec","toolName":"log_run","payloadJson":"{\"distanceM\":8047,\"durationS\":3300,\"enteredDistance\":5,\"enteredDistanceUnit\":\"mi\",\"enteredDuration\":\"manual from screenshot\",\"startedAtUtc\":null,\"avgHr\":null,\"maxHr\":null,\"rpe\":4,\"notes\":\"manual stub\",\"source\":\"image_evidence\",\"inferredFrom\":\"manual_stub\",\"confidence\":null}","confidence":null,"status":"Proposed"}
```
- Result: Pass

7. Verify proposal before confirmation
- DB verification observed: `1|0`
- Meaning: one proposal linked to the image raw input with null confidence, zero `run_logs` rows
- Result: Pass

8. Confirm proposal
- Endpoint: `POST /api/command-proposals/6a44084c-2c3c-49a9-8de0-7ebb251d1eec/confirm`
- Response:
```json
{"message":"Run entry committed."}
```
- Result: Pass

9. Verify committed run row
- DB verification observed: `1|8047|3300|image_evidence|manual_stub|null`
- Meaning: one run row, `8047` meters, `3300` seconds, `source=image_evidence`, `inferred_from=manual_stub`, `confidence=null`
- Result: Pass

10. Text-run regression smoke
- Message: `Log run 5 miles in 55 minutes`
- Confirm response:
```json
{"message":"Run entry committed."}
```
- DB verification observed: `1|8047|3300|chat|rule_based_text|0.9000`
- Result: Pass

11. Weight regression smoke
- Message: `Log weight 97.1 kg this morning.`
- Confirm response:
```json
{"message":"Weight entry committed."}
```
- DB verification observed: `1|97.100|97.100|kg`
- Result: Pass

## Final Outcome

Smoke test passed for Slice 2B:
- Image evidence creates a `raw_inputs` row.
- Image evidence creates `raw_input_attachments` metadata.
- Local dev storage writes the file under `storage/raw-input-attachments/...`.
- Upload alone creates no proposal and no run log.
- Manual/stub proposal links to the image raw input.
- Confirmation commits a `run_logs` row with `source=image_evidence`, `inferred_from=manual_stub`, and `confidence=null`.
- Text-run and weight regression smokes still pass.
