# Internal Tool Runtime v1

Status: Proposed

Internal Tool Runtime v1 defines Roadmap80's MCP-like internal tool model before building an MCP server. The goal is to make internal tools observable, deterministic, reliable, and session-aware first. External MCP exposure can come later as a thin adapter over this runtime.

## Goals

- Define a consistent internal tool contract.
- Make every tool invocation observable and replayable enough for debugging.
- Keep deterministic execution in C#.
- Tie tool invocations to `AgentSession`, `DraftProposal`, `CommandProposal`, and reasoning trace.
- Separate internal-only tools from tools that may later be exposed through MCP.
- Avoid building MCP transport before the internal runtime is stable.

## Non-Goals

- Do not build an MCP server yet.
- Do not expose personal health data to external clients.
- Do not let AI execute tools directly.
- Do not add autonomous commits.
- Do not replace existing deterministic domain tools in one step.

## Core Model

The internal runtime has four primary concepts:

- `ToolDefinition`
- `ToolInvocation`
- `ToolResult`
- `ToolRegistry`

The shape is intentionally MCP-like, but local-first and stricter about persistence, audit, and confirmation.

## ToolDefinition

`ToolDefinition` describes what a tool is allowed to do.

Over time, `ToolDefinition` should become the platform contract for a tool, not only a lookup record. The definition groups identity, schemas, execution behavior, security, observability, and lifecycle expectations in one place.

Suggested fields:

```text
ToolDefinition
- name
- capability
- version
- provider
- implementation
- description
- visibility
- category
- inputSchemaJson
- outputSchemaJson
- sideEffectLevel
- requiresConfirmation
- deterministic
- supportsRetry
- parallelizable
- streaming
- idempotencyKeyFields
- allowedOrigins
- requiredRole
- mayCallAI
- timeoutMs
- executionPolicy
- traceCategory
- logLevel
- metrics
- failureModes
```

Identity:
- `name`: concrete executable tool name, such as `context.last_run.resolve`.
- `capability`: semantic capability the tool satisfies, such as `RunContextResolution`.
- `provider`: owning module/plugin, such as `Health`.
- `implementation`: implementation name/version, such as `LastRunResolverV1`.

The orchestrator should prefer selecting by capability, then resolving to a specific tool implementation through the registry. This keeps the reasoning engine from caring which plugin or implementation satisfies a capability.

Visibility:
- `internal_only`
- `mcp_candidate`
- `mcp_exposed` later only

Categories:
- `evidence`
- `context`
- `extraction`
- `completion`
- `validation`
- `proposal`
- `commit`
- `query`
- `maintenance`

Side effect levels:
- `none`: read-only or pure calculation.
- `draft`: modifies draft/session state only.
- `proposal`: creates or updates confirmable proposals.
- `commit`: writes committed log tables after confirmation.
- `maintenance`: cleanup, backup, restore, or developer-only data operations.

Rules:
- Tools must declare whether they require confirmation.
- Commit tools require confirmation.
- AI-facing extraction tools may create proposals or drafts, but must not commit.
- Tools that query data must declare whether deleted/non-real-user data can be included.
- Tools should declare whether they can retry, run in parallel, stream output, or require network/AI resources.

## ToolExecutionPolicy

`ToolExecutionPolicy` describes how a tool may run.

Suggested fields:

```text
ToolExecutionPolicy
- supportsRetry
- retryCount
- backoffStrategy
- maxDurationMs
- circuitBreakerKey
- requiresNetwork
- requiresAI
- fallbackAllowed
- cancellable
- parallelizable
- timeoutStatus
```

Policy is intentionally separate from business logic. A context lookup, AI extraction, database commit, backup, and cleanup operation all have different reliability expectations.

Rules:
- Commit tools should usually be retry-conservative and idempotent.
- AI tools may retry transient transport failures, but must not invent fallback semantic extraction in C#.
- Maintenance tools should require explicit environment and confirmation policy.
- If a tool times out or is cancelled, the session must remain inspectable and resumable when safe.

## ToolInvocation

`ToolInvocation` records one attempted tool call.

Suggested fields:

```text
ToolInvocation
- id
- agentSessionId
- reasoningSessionId
- draftProposalId
- commandProposalId
- rawInputId
- toolName
- toolVersion
- sequence
- actor
- inputJson
- inputSummary
- startedAtUtc
- completedAtUtc
- status
- durationMs
- idempotencyKey
- diagnosticsJson
- error
```

Actors:
- `csharp_orchestrator`
- `ai_planner`
- `user`
- `system`
- `developer`

Important distinction:
- AI may identify semantic intent or propose a canonical operation.
- The orchestrator maps that intent to capabilities and tools.
- C# decides whether an actual `ToolInvocation` occurs.
- C# owns invocation persistence and execution.

Statuses:
- `queued`
- `running`
- `succeeded`
- `failed`
- `skipped`
- `blocked`
- `requires_confirmation`

Rules:
- Every capability/tool execution that affects reasoning state should create a `ToolInvocation`.
- Invocation records should preserve input ids and summaries, but avoid duplicating large evidence blobs.
- Invocation input should be structured JSON, not unbounded prose.
- ToolInvocation is orchestration/audit state, not committed health data.

## ToolResult

`ToolResult` is the structured result of a tool invocation.

Conceptually, `ToolResult` is closer to an observable event than a simple return value. The system should be able to rebuild useful `WorkingMemory` from durable tool outputs without replaying arbitrary code.

Suggested fields:

```text
ToolResult
- invocationId
- success
- status
- outputJson
- outputSummary
- observationsJson
- createdObjectType
- createdObjectId
- updatedObjectType
- updatedObjectId
- validationErrorsJson
- warningsJson
- diagnosticsJson
- error
```

Result categories:
- `observation`: context, lookup, or query result.
- `draft_patch`: changes to `DraftProposal`.
- `proposal`: created or updated `CommandProposal`.
- `commit_result`: committed log mutation result.
- `clarification`: question or missing-context result.
- `failure`: validation, missing context, ambiguous context, or technical error.

Rules:
- Tool results are persisted as observations when they may be needed to reconstruct `WorkingMemory`.
- Tool results may be summarized into `ReasoningTraceEvent`.
- Tool results must not silently discard meaningful information.
- Failed tool results are first-class outcomes, not exceptions to hide.
- When a tool produces domain-relevant facts, the result should capture the observable output, not just a success flag.

Event-like flow:

```text
ToolInvocation
-> ToolResult
-> AgentSession observations
-> ReasoningTrace projection
-> WorkingMemory reconstruction
```

## ToolRegistry

`ToolRegistry` is the source of truth for available internal tools.

Responsibilities:
- Register tool definitions.
- Validate invocation input against schemas.
- Enforce visibility and environment rules.
- Enforce confirmation requirements.
- Route to the C# executor.
- Resolve semantic capabilities to concrete tool implementations.
- Provide a capability subset to `CurrentContext`.
- Prevent unknown or deprecated tools from running.

Must not:
- Let AI call arbitrary functions by name.
- Expose internal-only tools through MCP accidentally.
- Execute commit tools without a confirmed `CommandProposal`.

Registry examples:

```text
ToolRegistry
- find(name)
- findByCapability(capability)
- listInternal()
- listForCapability(capability)
- listMcpCandidates()
- validateInput(name, inputJson)
- execute(invocation)
```

## Execution Lifecycle

1. Orchestrator identifies the next required capability.
2. If semantic understanding is required, AI returns intent or canonical operation, not a command to execute.
3. Orchestrator maps the intent to a capability.
4. ToolRegistry resolves the capability to a concrete allowed tool.
5. ToolRegistry validates the tool name, visibility, and structured input.
6. C# creates `ToolInvocation` with status `queued` or `running`.
7. Executor runs deterministic logic or an approved AI adapter.
8. Executor returns `ToolResult`.
9. C# persists result and observations.
10. C# updates `AgentSession`, `DraftProposal`, `CommandProposal`, or committed tables according to the tool's side-effect level.
11. C# emits or updates `ReasoningTraceEvent` projection.
12. Orchestrator decides the next state: continue, clarify, propose, await confirmation, commit, fail, or abandon.

Failure behavior:
- Validation failure returns structured errors.
- Missing context returns a clarification or safe failure.
- Ambiguous context returns candidate observations.
- Technical failure records diagnostics and leaves durable state inspectable.
- Tool timeout records failure and leaves session resumable when safe.

## Relationship To AgentSession

`AgentSession` owns orchestration continuity. Tool invocations are session-scoped.

Each `ToolInvocation` should reference:
- `agentSessionId`
- current `draftProposalId`, when applicable
- triggering `rawInputId`
- current `commandProposalId`, when applicable

`AgentSession` uses persisted tool observations to rebuild `WorkingMemory`.

Examples:
- `context.last_run.resolve` observation says no previous run exists.
- `clarification.ask` observation stores the exact question.
- `clarification.answer` observation links the `Yes` raw input.
- `proposal.create` observation links the created proposal id.

Rule:
- If a tool result matters for a future turn, it must be persisted somewhere reconstructable, not only in process memory.

## Relationship To ReasoningTrace

`ReasoningTraceEvent` is the developer-facing timeline.

The trace should be treated as a projection of `ToolInvocation` plus `ToolResult` whenever possible. `ToolInvocation` and `ToolResult` are the durable audit facts; `ReasoningTraceEvent` is the readable rendering for developers.

Tool runtime should emit trace events for:
- invocation started
- invocation succeeded
- invocation failed
- validation blocked
- clarification produced
- proposal created
- commit succeeded/failed

Trace event fields can be derived from invocation/result:
- capability/tool name
- input summary
- output summary
- status
- duration
- diagnostics
- AI model and token usage when applicable

Important boundary:
- `ToolInvocation` and `ToolResult` are reconstructable orchestration state.
- `ReasoningTraceEvent` explains what happened.
- C# should not use trace prose to infer domain meaning.
- Avoid duplicating persistence where a trace can be derived from invocation/result records.

## CurrentContext As A Tool

Current context building should not be special hidden orchestration logic. It should be represented as an internal deterministic tool.

Candidate tool:

```text
context.current.build
```

Inputs:
- active `AgentSession`
- current `RawInput`
- active `DraftProposal`
- requested capability subset
- token budget
- environment

Outputs:
- context envelope
- included evidence ids
- included committed entry ids
- reasons for inclusion
- excluded categories summary
- token estimate
- diagnostics

Rules:
- Context building may choose and summarize relevant context.
- Context building must preserve evidence ids.
- Context building must not infer semantic meaning from prose.
- Context building should produce a `ToolResult` that can be inspected and summarized in trace.
- The orchestrator decides when context must be rebuilt.

## Internal-Only Tools

These should remain internal-only in v1:

- `context.last_run.resolve`
- `context.meal.resolve`
- `draft.merge`
- `draft.complete`
- `draft.validate`
- `clarification.ask`
- `clarification.route_answer`
- `proposal.create`
- `proposal.confirm`
- `proposal.reject`
- `dev.cleanup_non_real_data`
- `personal.backup`
- `personal.restore`
- any tool that exposes raw personal evidence broadly
- any tool that mutates committed data without explicit user confirmation

Reasons:
- They depend on internal ids and trust boundaries.
- They may expose sensitive personal data.
- They may mutate local/personal data.
- They are part of orchestration, not external API surface.

## MCP Candidate Tools

These might later be exposed through MCP after the internal runtime is stable:

- `log.weight.propose`
- `log.run.propose`
- `log.meal.propose`
- `log.capture.propose`
- `log.friction.propose`
- `entry.update.propose`
- `entry.delete.propose`
- `recent.entries.query`
- `pending.proposals.query`
- `proposal.status.query`
- `reasoning.session.query`

MCP exposure rules:
- External MCP clients should create proposals, not commits.
- Commit actions require explicit confirmation through Roadmap80's own control surface.
- Personal data queries require strict scoping and redaction rules.
- MCP tools must not bypass `AgentSession`, `DraftProposal`, or `CommandProposal`.
- MCP transport must be an adapter over ToolRegistry, not a separate execution path.

## AI And Tool Runtime Boundary

AI may:
- identify semantic intent
- produce canonical operations
- identify desired capability
- suggest clarification wording
- interpret user meaning
- preserve narrative and uncertainty

AI must not:
- choose concrete tool names as an execution instruction
- execute tools directly
- choose database ids not provided by C# context
- persist invocation records
- mutate `AgentSession`
- mark proposals committed
- decide confirmation

C# must:
- validate AI output
- map semantic intent to capabilities and actual tool invocations
- persist invocation/result records
- enforce confirmation
- emit reasoning trace
- update durable state

Prompt boundary:
- Prompts should describe capabilities and semantic operations, not ask the model to call internal tool names.
- Tool names are runtime implementation details.
- The model can say "update last run"; C# decides that this requires context resolution, draft merge, validation, and proposal creation.

## Runtime Layering

The architecture is converging toward four layers:

```text
Application Layer
- Roadmap80 health capture
- future MES, finance, reading, or assistant domains

Reasoning Runtime
- Orchestrator
- AgentSession
- WorkingMemory
- DraftProposal
- CurrentContext

Tool Runtime
- ToolRegistry
- ToolDefinition
- ToolInvocation
- ToolResult
- ToolExecutionPolicy

Infrastructure
- Database
- AI provider
- MCP transport later
- filesystem
- cloud services later
```

Application features should remain thin over the reusable reasoning and tool runtimes. Health capture is one domain using the runtime, not the runtime itself.

## Reliability Requirements

Internal tools should support:

- structured input validation
- predictable failure modes
- idempotency where appropriate
- timeout handling
- durable observations
- trace emission
- environment guardrails
- confirmation guardrails
- deterministic tests

Minimum v1 test expectations:
- invalid input creates failed invocation and no proposal
- missing context creates observation and clarification
- successful proposal creation links session, draft, raw input, and proposal
- commit tool cannot run without confirmed proposal
- trace events reflect tool invocation status

## Open Questions

- Should `ToolDefinition` be split into identity, schema, execution, security, observability, and lifecycle sub-objects?
- Should tool capability and implementation resolution become plugin-oriented from the start?
- Should `ToolInvocation` and `AgentInvocation` be the same table?
- Should `ToolResult` be embedded in invocation rows or stored separately?
- Should `ReasoningTraceEvent` be stored independently or generated as a projection?
- How much input/output JSON should be retained for personal data minimization?
- What redaction policy is needed before MCP exposure?
- Should MCP candidates be opt-in per environment?
- How should tool versions be migrated when schemas change?
- Which tools are allowed to run in parallel inside one `AgentSession` iteration?
- How should cancellation work for long-running AI or infrastructure tools?

## Recommended First Slice

Before MCP:

1. Add internal `ToolDefinition` registry metadata for existing deterministic domain tools.
2. Add minimal `ToolExecutionPolicy` metadata for timeout, retry, confirmation, and AI/network requirements.
3. Persist `ToolInvocation` and `ToolResult` for context building, context resolution, proposal creation, and commit tools.
4. Link invocations to `AgentSession`, `DraftProposal`, `CommandProposal`, and `RawInput`.
5. Emit or derive `ReasoningTraceEvent` from invocation/result records.
6. Add tests for failed validation, missing context, proposal creation, and commit result observability.

Only after this is reliable should Roadmap80 expose selected tools through MCP.
