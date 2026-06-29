# Slice 1 Freeze: Weight Log From Chat

Date: 2026-06-28
Status Owner: Roadmap80 Coach MVP

## 1. Scope Completed

Slice 1 delivered exactly one vertical slice:
- Log weight from chat

Implemented behavior:
- Chat input is accepted by the API.
- A command proposal is created from chat intent extraction.
- No write is made to `weight_logs` before confirmation.
- User confirmation commits the proposal.
- Deterministic validation and commit logic writes the final row.

Out of scope for Slice 1 (not implemented here):
- Run logging
- Weekly summary
- Broader memory features

## 2. Architecture Seams Proven

The required seams are implemented and validated:
- Chat input: API accepts natural language message.
- Proposal: system creates a proposal record in `command_proposals`.
- No write before confirm: proposal creation does not insert into `weight_logs`.
- Confirm: explicit confirm endpoint transitions proposal to committed.
- Deterministic commit: domain/tool validation performs deterministic write rules.
- Postgres persistence: committed data persists in PostgreSQL.

## 3. Database Status

Current database state is aligned to idiomatic PostgreSQL physical naming:
- snake_case physical names confirmed
- Tables include `weight_logs` and `command_proposals`
- Columns include:
  - canonical `weight_kg`
  - provenance `entered_value`
  - provenance `entered_unit`

Additional note:
- C# entity properties remain PascalCase while physical DB names are snake_case.

## 4. Test Status

Automated tests for Slice 1 are passing.

Validated test outcomes:
- Proposal creation does not write `weight_logs`.
- Confirmation writes exactly one `weight_logs` record with expected values.

Build and test checks:
- `dotnet build`: pass
- `dotnet test`: pass

## 5. Smoke Test Status

Live end-to-end smoke test is passing.

Validated flow:
1. Start Postgres.
2. Start API.
3. Send chat message: "Log weight 97.1 kg this morning."
4. Verify proposal created.
5. Verify `weight_logs` count is 0 before confirm.
6. Confirm proposal.
7. Verify `weight_logs` count is 1 after confirm.
8. Verify values are `weight_kg=97.1`, `entered_value=97.1`, `entered_unit=kg`.

Reference evidence:
- `docs/smoke-tests/weight-log.md`

## 6. Known Limitations

- Intent extraction is currently regex stub logic (OpenAI adapter seam exists, full model extraction not enabled).
- Only one tool is active in the registry (`log_weight`).
- No Slice 2 (run logging) behavior is included.
- No weekly summary behavior is included.

## 7. Explicit Rule

Do not add Slice 2 until this document says Slice 1 is frozen.

This document now declares Slice 1 frozen based on passing build, tests, migration, and smoke test.

## 8. Final Freeze Decision

Final decision: Frozen

Freeze criteria check:
- Build: Pass
- Tests: Pass
- Migration: Pass
- Smoke test: Pass
