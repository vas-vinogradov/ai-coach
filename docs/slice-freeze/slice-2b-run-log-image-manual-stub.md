# Slice 2B Freeze: Image Run Log Manual Stub

Date: 2026-06-28
Status Owner: Roadmap80 Coach MVP

## 1. Scope Completed

Slice 2B adds image/evidence-based run logging with manual/stub extraction.

Implemented behavior:
- `POST /api/raw-inputs/image-run-evidence` accepts one or more image attachments.
- Upload creates a `raw_inputs` row with `source_type=image_evidence`.
- Upload creates `raw_input_attachments` metadata rows.
- Local dev storage writes image files under `storage/raw-input-attachments/...`.
- Upload alone does not create a command proposal.
- Upload alone does not write to `run_logs`.
- `POST /api/raw-inputs/{rawInputId}/run-proposals/manual-stub` creates a `log_run` command proposal linked to the image raw input.
- Existing confirmation endpoint commits the run log deterministically.

Out of scope:
- OCR
- vision AI
- automatic extraction
- dashboards
- memory
- weekly summary
- bundles
- field-level provenance

## 2. Data Model Proven

New table:
- `raw_input_attachments`

Attachment metadata fields:
- `id`
- `raw_input_id`
- `user_id`
- `attachment_type`
- `content_type`
- `original_file_name`
- `storage_uri`
- `storage_provider`
- `size_bytes`
- `sha256_hash`
- `created_at_utc`

Relationship proven:
- `raw_input_attachments.raw_input_id` references `raw_inputs.id`.
- Manual/stub command proposals use existing `command_proposals.raw_input_id`.

## 3. Storage Proven

Local dev storage strategy:
- provider: `local_dev`
- URI shape: `local://raw-input-attachments/{rawInputId}/{attachmentId}-{safeFileName}`
- filesystem path: `storage/raw-input-attachments/{rawInputId}/{attachmentId}-{safeFileName}`
- `storage/` is repo-ignored.

Smoke evidence:
- Stored file path existed for uploaded PNG evidence.
- Metadata stored `size_bytes=16`.
- Metadata stored SHA-256 hash `42eb69ec379e5a1308558dac560940d96ab5a0981bfc10b6df218611eacfba9a`.

## 4. Manual Stub Provenance Proven

Manual/stub proposals set:
- `source=image_evidence`
- `inferred_from=manual_stub`
- `confidence=null`

Smoke evidence after confirmation:
- `1|8047|3300|image_evidence|manual_stub|null`

Meaning:
- one `run_logs` row
- `distance_m=8047`
- `duration_s=3300`
- `source=image_evidence`
- `inferred_from=manual_stub`
- `confidence=null`

## 5. Test Status

Automated test status: Pass

Verified by tests:
- Upload creates a raw input.
- Upload creates attachment metadata.
- Upload stores a file.
- Upload does not create a proposal or run log.
- Unsupported image content type is rejected.
- Manual/stub creation creates a proposal linked to the raw input.
- Confirmation commits a run log with `source=image_evidence`, `inferred_from=manual_stub`, and `confidence=null`.
- Existing weight tests still pass.
- Existing text-run tests still pass.

Command status:
- `dotnet build`: Pass
- `dotnet test`: Pass (`11` passed, `0` failed)
- Migrations: Pass

## 6. Smoke Test Status

Image/manual-stub smoke test status: Pass

Reference:
- `docs/smoke-tests/run-log-image-manual-stub.md`

Validated:
- Upload produced `raw_inputs=1`, `raw_input_attachments=1`, `command_proposals=0`, `run_logs=0`.
- Manual/stub proposal produced one linked proposal and no run row before confirmation.
- Confirmation committed one image-evidence run row.

Regression smoke status:
- Text-run smoke: Pass
- Weight smoke: Pass

Regression evidence:
- Text run committed `1|8047|3300|chat|rule_based_text|0.9000`.
- Weight committed `1|97.100|97.100|kg`.

## 7. Known Limitations

- No OCR.
- No vision AI.
- No automatic extraction from images.
- No image preview or retrieval endpoint.
- No delete/replace attachment behavior.
- No cloud storage.
- No field-level provenance.
- One message/input still creates at most one proposal.
- Bundles remain deferred.

## 8. Final Freeze Decision

Final decision: Frozen

Freeze criteria check:
- Build: Pass
- Tests: Pass
- Migrations: Pass
- Image/manual-stub smoke test: Pass
- Text-run smoke regression: Pass
- Weight smoke regression: Pass

Slice 2B is frozen because all required freeze criteria passed.
