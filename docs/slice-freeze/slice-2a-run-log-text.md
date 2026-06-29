# Slice 2A Freeze: Text Run Log From Chat

Date: 2026-06-28
Status Owner: Roadmap80 Coach MVP

## 1. Scope Completed

Slice 2A adds text-based run logging through the existing conversation pipeline and raw input spine.

Implemented behavior:
- Chat input creates a `raw_inputs` row.
- Rule-based planning/extraction can create a `log_run` command proposal.
- The command proposal links to `raw_input_id`.
- Proposal creation does not write to `run_logs`.
- Explicit confirmation commits exactly one `run_logs` row.
- Commit path is deterministic validation plus persistence.

Out of scope for Slice 2A:
- image upload
- attachments
- bundles
- AI/OpenAI extraction
- memory
- dashboards
- weekly summary

## 2. Architecture Seams Proven

The Slice 2A write path preserves the established seams:
- `IConversationPlanner` decides that a `log_run` command should be proposed.
- Rule-based extraction creates a strongly typed `LogRunPayload`.
- `ChatWorkflowService` persists raw input, chat message, and command proposal records.
- Proposal creation remains separate from domain writes.
- `LogRunTool` validates and commits deterministically after explicit confirmation.
- The existing tool registry path supports `log_run`.

The current planner still produces at most one proposal per message. Multi-command bundles remain deferred.

## 3. Raw Input Linkage Proven

Raw input linkage was verified for run logging:
- Incoming run text creates one `raw_inputs` row.
- The resulting `command_proposals` row stores `raw_input_id`.
- A database join from `command_proposals.raw_input_id` to `raw_inputs.id` succeeds.
- Proposal creation still leaves `run_logs` empty before confirmation.

Smoke evidence:
- Before confirm for `Log run 5 miles in 55 minutes`: `1|1|1|0`
- Meaning: `raw_inputs=1`, `command_proposals=1`, proposal/raw-input join count `1`, `run_logs=0`

## 4. Run Provenance Fields Proven

Run log table:
- `run_logs`

Canonical fields proven:
- `distance_m`
- `duration_s`

Optional fields proven:
- `avg_hr`
- `rpe`

Provenance/display fields proven:
- `entered_distance`
- `entered_distance_unit`
- `entered_duration`
- `source`
- `inferred_from`
- `confidence`

Smoke evidence after confirm:
- `1|8047|3300|5.000|mi|in 55 minutes|chat|rule_based_text|0.9000`
- Meaning: one row, `8047` meters, `3300` seconds, entered distance `5 mi`, entered duration `in 55 minutes`, `source=chat`, `inferred_from=rule_based_text`, `confidence=0.9000`

Second supported example proven:
- Input: `Ran 10.01 miles 2:17:08 avg HR 138 RPE 5`
- Stored evidence: `1|16110|8228|138|5`

## 5. Test Status

Automated test status: Pass

Verified by tests:
- Existing weight tests still pass.
- Run chat creates a raw input.
- Run proposal links to `raw_input_id`.
- Proposal alone does not write `run_logs`.
- Confirm writes exactly one `run_logs` row.
- Miles convert to meters.
- Duration text and clock duration convert to seconds.
- HR/RPE validation rejects invalid values.

Command status:
- `dotnet build`: Pass
- `dotnet test`: Pass (`8` passed, `0` failed)
- Migration: Pass

## 6. Smoke Test Status

Run text smoke test status: Pass

Reference:
- `docs/smoke-tests/run-log-text.md`

Validated end-to-end behavior:
- `Log run 5 miles in 55 minutes` creates a linked proposal and commits `8047` meters and `3300` seconds.
- `Ran 10.01 miles 2:17:08 avg HR 138 RPE 5` commits `16110` meters, `8228` seconds, `avg_hr=138`, and `rpe=5`.
- Stored provenance includes `source=chat`, `inferred_from=rule_based_text`, and `confidence=0.9000`.

Weight smoke regression status: Pass

Validated:
- Weight proposal still links to raw input.
- No `weight_logs` row is written before confirmation.
- Confirmation writes one row with `97.100|97.100|kg`.

## 7. Known Limitations

- Extraction is rule-based regex, not AI extraction.
- One message still creates at most one proposal.
- Bundles remain deferred.
- No image or attachment path is implemented.
- No dashboards, memory, weekly summary, or OpenAI calls are implemented.

## 8. Final Freeze Decision

Final decision: Frozen

Freeze criteria check:
- Build: Pass
- Tests: Pass
- Migration: Pass
- Run text smoke test: Pass
- Weight smoke test: Pass

Slice 2A is frozen because all required freeze criteria passed.
