# ADR 0006: Raw Input Spine

## Status
Accepted

## Context
The write path already separates user interaction, planning, proposal, confirmation, and deterministic commit. As more interaction types are added later, command proposals need an immutable source record that preserves what the user actually sent.

Without that source record, proposals can be audited only by inspecting chat messages and payload JSON separately. That is workable for Slice 1, but it becomes weak once a single input can eventually produce multiple planned commands or clarification steps.

## Decision
Add a `raw_inputs` table and link command proposals to it with nullable `command_proposals.raw_input_id`.

For chat messages, `POST /api/chat/messages` creates a `raw_inputs` row with:
- `source_type = chat_text`
- the original message in `raw_message`
- `received_at_utc`
- `correlation_id`
- `created_at_utc`

If the planner creates a command proposal, that proposal stores the corresponding `raw_input_id`.

## Current Scope
The raw input spine does not change Slice 1 behavior:
- A supported weight message still creates one command proposal.
- Creating a proposal still does not write to `weight_logs`.
- Confirmation still commits through the deterministic domain tool.

The proposal link is nullable so existing proposals and migrations remain compatible.

## Deferred Work
This ADR does not add attachments, image input, command bundles, AI extraction, memory, dashboards, weekly summaries, or new domain logging features.

Future work can attach other source types to the same spine, but those source types should be added deliberately with their own validation and smoke coverage.

## Consequences
- Every new chat message has an immutable raw input record.
- Command proposals can be traced back to the input that produced them.
- The planner still decides what commands should be proposed.
- Domain tools still validate and commit commands deterministically.
- `ChatWorkflowService` coordinates raw input, chat message, and proposal persistence.
