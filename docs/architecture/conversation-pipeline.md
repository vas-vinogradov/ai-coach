# Conversation Pipeline

This document describes the conversation processing pipeline used by the current MVP.

## Flow

```mermaid
flowchart TD
    A[Conversation Input] --> B[Raw Input Store raw_inputs]
    B --> C[IConversationPlanner]
    C --> D[ConversationPlan]
    D --> E[PlannedCommand]
    E --> F[Proposal Store command_proposals]
    B --> F
    F --> G[Deterministic Validation]
    G --> H[User Confirmation]
    H --> I[Deterministic Commit via Domain Tool]
    I --> J[(PostgreSQL)]

    C --> K[IIntentClassifier]
    K --> L[IntentResult]
    L --> M[IntentRouter]
    M --> N[ICommandExtractor]
    N --> E
```

## Responsibilities

- Raw Input Store: persist the immutable incoming user input and correlation id before linking any proposal to it.
- IConversationPlanner: choose response type, identify planned commands, assign confidence, and return clarification questions when needed.
- ConversationPlan: hold zero or more PlannedCommand values plus response-level confidence and optional clarification questions.
- PlannedCommand: describe one proposed command payload before it becomes a persisted command proposal.
- IIntentClassifier: classify user intent only (no metrics extraction).
- IntentRouter: select appropriate command extractors for the intent class.
- ICommandExtractor: create strongly typed command payloads only.
- Proposal: persist pending command only.
- Validation/Commit: deterministic code only, no AI.

## Current Behavior

The current implementation preserves the Slice 1 write path:
- Every chat message creates one `raw_inputs` row with `source_type = chat_text`.
- One user message can create at most one command proposal.
- A command proposal created from chat links back to its `raw_input_id`.
- A weight message such as `Log weight 97.1 kg` plans one `log_weight` command.
- Creating a proposal does not write to the domain log table.
- Confirmation commits through the deterministic domain tool.

## Future Multi-Command Path

The planner seam exists so a future message can plan multiple commands before persistence. For example, a single message could eventually produce separate planned commands for run, fueling, and symptom logging.

That bundle behavior is not implemented yet. Today the planner deliberately stops after the first successful command extraction, so existing proposal and confirmation behavior stays unchanged.
