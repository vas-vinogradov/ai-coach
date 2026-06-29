# ADR 0001: Two-Phase AI Write Path

## Status
Accepted

## Context
Roadmap80 Coach uses AI for intent extraction and coaching. Direct AI writes would mix probabilistic output with authoritative persistence and violate deterministic validation requirements.

## Decision
All write operations follow two phases:
1. Propose command from interaction input (chat for MVP).
2. Confirm and commit through deterministic domain code.

Phase 1 writes only to command proposal records. Phase 2 validates payload and commits domain data.

## Consequences
- Reduced risk of accidental or invalid state changes.
- Explicit confirmation UX before mutation.
- Easier auditing of proposed versus committed actions.
