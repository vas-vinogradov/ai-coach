# Slice 2 Freeze: Run Log From Chat

Date: 2026-06-28
Status Owner: Roadmap80 Coach MVP

## Scope Completed

Slice 2 delivered one additional vertical slice without expanding beyond scope:
- Log run from chat

Implemented behavior:
- Chat input creates a `log_run` command proposal.
- Proposal does not write to `run_logs`.
- Explicit confirmation commits to `run_logs`.
- Commit path is deterministic validation + persistence.

Not implemented in Slice 2:
- Weekly summary
- Dashboards
- AI/OpenAI calls
- Memory/photos

## Architecture Seams Preserved

Slice 1 architecture was preserved:
- chat -> proposal -> confirm -> commit
- deterministic commit handlers
- PostgreSQL persistence through EF Core
- tool registry pattern extended with `log_run`

No broad refactor of Slice 1 was introduced.

## Database Status

Schema additions for Slice 2:
- New table: `run_logs`

Canonical fields:
- `distance_m`
- `duration_s`

Provenance/display fields:
- `entered_distance`
- `entered_distance_unit`
- `entered_duration`

Optional fields added:
- `started_at_utc`
- `avg_hr`
- `max_hr`
- `rpe`
- `notes`

Naming remains snake_case physically in PostgreSQL.

## Test Status

Automated test status: Pass

Verified by tests:
- Proposal alone does not write `run_logs`
- Confirm writes exactly one `run_logs` row
- Miles convert to meters
- Duration text/clock converts to seconds

Command status:
- `dotnet build`: pass
- `dotnet test`: pass (5 passed, 0 failed)

## Smoke Test Status

Live smoke test status: Pass

Reference:
- `docs/smoke-tests/run-log.md`

Validated end-to-end behavior:
- Proposal created from chat message
- No write before confirm
- Confirm writes one row
- Stored values matched expected conversion and provenance data

## Known Limitations

- Extraction is rule-based regex (stub strategy), not LLM extraction.
- Tool registry currently includes only `log_weight` and `log_run`.
- Weekly summary remains intentionally out of scope.

## Final Freeze Decision

Final decision: Frozen

Freeze criteria check:
- Build: Pass
- Tests: Pass
- Migration: Pass
- Smoke test: Pass
