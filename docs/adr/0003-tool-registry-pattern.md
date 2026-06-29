# ADR 0003: Tool Registry Pattern

## Status
Accepted

## Context
Capabilities must be interaction-agnostic and discoverable as domain tools before UI-specific behavior expands.

## Decision
Use a tool registry where each domain capability is represented by a tool implementing proposal and commit behavior.

For MVP, register only one tool: log_weight.

## Consequences
- New capabilities can be added by registering tools without redesigning orchestration.
- Shared business behavior across chat and future interfaces.
- Controlled MVP scope by limiting registry entries.
