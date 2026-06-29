# ADR 0004: Interaction-Agnostic Architecture

## Status
Accepted

## Context
Roadmap80 Coach must support future channels (forms, dashboards, voice) without re-implementing domain logic.

## Decision
Interaction adapters only capture user input and render output. Application orchestration routes to domain tools. Domain and persistence layers remain channel-independent.

## Consequences
- Chat is the first adapter, not the architecture center.
- Future interface additions are incremental.
- Reduced risk of business logic duplication across UI surfaces.
