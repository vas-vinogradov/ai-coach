# ADR 0007: Capture Log for Lightweight v1 Domains

Status: Accepted

## Context

Roadmap80 v1.0 needs frictionless capture beyond the frozen weight, meal, and run slices. The missing domains are lightweight daily facts: sleep, naps, symptoms, notes, water, supplements, and optional mood.

## Decision

Add a `capture_logs` table for lightweight capture domains while preserving the existing Raw Input -> Planner -> Proposal -> Confirm -> deterministic commit path.

Existing dedicated tables remain unchanged:

- `weight_logs`
- `meal_logs`
- `run_logs`

The new table supports:

- `sleep`
- `nap`
- `symptom`
- `note`
- `water`
- `supplement`
- `mood`

Correction commands are modeled as proposals too:

- `delete_last_entry`
- `update_last_entry`

## Consequences

- Today's Timeline can combine dedicated logs and capture logs.
- The first usable capture version avoids adding analytics, AI vision, OCR, memory, or integrations.
- Later slices can promote any capture category into a dedicated table if richer behavior becomes necessary.
