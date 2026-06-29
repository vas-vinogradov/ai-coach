# ADR 0005: Conversation Planner Seam

## Status
Accepted

## Context
The conversation pipeline now separates intent classification, routing, extraction, proposal persistence, confirmation, and deterministic commit. That separation keeps Slice 1 stable, but future inputs may naturally contain more than one action.

Example future input:

`Long run 10 miles with DIY drink caused light calf pain`

That kind of message may eventually need several proposed commands, such as logging a run, fueling, and a symptom. The system needs a place to decide what should be proposed without moving that responsibility into persistence orchestration or deterministic domain tools.

## Decision
Introduce a thin `IConversationPlanner` seam that returns a `ConversationPlan`.

The planner is responsible for:
- Choosing the workflow or response type.
- Identifying planned commands.
- Assigning confidence.
- Returning clarification questions when needed.

For the current slice, the rule-based planner returns at most one `PlannedCommand`. This preserves the existing Slice 1 behavior where one supported message creates one command proposal, and proposal confirmation commits exactly one domain write.

The planner currently delegates to the existing rule-based classifier, router, and command extractors. No AI calls are part of this decision.

## Deferred Bundles
Multiple planned commands are supported by the shape of `ConversationPlan`, but command bundles are intentionally deferred.

Bundles need product and persistence decisions that are not required for Slice 1 stability:
- Whether multiple commands are confirmed together or one at a time.
- How partial failure should work.
- How clarification should apply to one planned command versus the whole message.
- How proposal ordering and dependencies should be represented.

Deferring bundles keeps the current write path simple and prevents accidental changes to the frozen Slice 1 behavior.

## Developer Note
The planner decides what commands should be proposed.

Domain tools validate and commit commands deterministically.

`ChatWorkflowService` coordinates persistence only: it stores chat messages and command proposals, then invokes the selected domain tool during confirmation.

## Consequences
- The application now has a clear seam for future multi-command planning.
- Current behavior remains one message to one proposal.
- The deterministic confirm-and-commit boundary remains unchanged.
- Future bundle behavior can be added deliberately without changing command tools into planners.
