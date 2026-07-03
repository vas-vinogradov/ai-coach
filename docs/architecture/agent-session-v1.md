# AgentSession v1

Status: Proposed

AgentSession v1 defines the persistent orchestration state for Roadmap80 AI-assisted capture. It complements `reasoning-engine-v1.md` and `current-context-v1.md`.

Roadmap80 needs to reason across multiple turns, browser reloads, phone handoffs, server restarts, and delayed answers. `WorkingMemory` is intentionally transient, so it cannot be the durable holder of orchestration state. `DraftProposal` stores the evolving proposal, but it should not own routing, question state, capability invocation history, or session lifecycle. `AgentSession` fills that gap.

## Core Rules

- `WorkingMemory` is transient and rebuildable.
- `AgentSession` is persistent orchestration state.
- `RawInput` remains immutable evidence.
- `DraftProposal` remains persistent evolving proposal state.
- Tool results are persisted as observations.
- AI never owns durable state.
- C# routes user answers to active sessions before fresh extraction.
- C# owns session lifecycle, routing, persistence, deterministic execution, and commit.

## Why AgentSession Exists

Without a persistent session, short answers like `Yes`, `No`, `that one`, `not that one`, or `950` can be misread as standalone messages after a reload or restart.

`AgentSession` gives the engine a durable place to remember:

- which draft is active
- which question was last asked
- which answer shape is expected
- which capabilities were invoked
- which references were resolved or failed
- which tool observations were produced
- whether the session is waiting, ready, abandoned, or complete

It is not memory in the coaching sense. It is orchestration state for one bounded capture task.

## Main Object: AgentSession

Responsibility:
- Persist the state needed to continue an in-flight capture task.
- Route future user evidence to the correct draft before fresh AI extraction.
- Track capability/tool invocations and observations.
- Enforce expiration and abandonment.

Lifetime:
- Created when a chat input starts or resumes a multi-turn reasoning task.
- Remains active while waiting for clarification, proposal confirmation, or additional evidence.
- Ends when committed, rejected, abandoned, expired, or failed.

Ownership:
- C# creates, updates, routes, and closes it.
- AI may see selected session context through `CurrentContext`, but AI does not own or mutate `AgentSession`.

Suggested fields:

```text
AgentSession
- id
- userId
- status
- currentDraftProposalId
- currentCommandProposalId
- rootRawInputId
- latestRawInputId
- lastAssistantQuestionId
- expectedAnswerKind
- activeCapability
- activeTarget
- stateJson
- routingHintsJson
- expiresAtUtc
- abandonedAtUtc
- completedAtUtc
- createdAtUtc
- updatedAtUtc
```

Suggested statuses:

- `active`
- `waiting_for_user`
- `ready_to_propose`
- `awaiting_confirmation`
- `committed`
- `rejected`
- `abandoned`
- `expired`
- `failed`

Must not:
- Store committed health facts.
- Replace `DraftProposal`.
- Replace immutable `RawInput`.
- Become hidden long-term user memory.
- Allow AI to choose ids or durable state transitions.

## WorkingMemory Reconstruction

`WorkingMemory` is rebuilt for each engine turn from persisted state.

Inputs:
- current `RawInput`
- `AgentSession`
- active `DraftProposal`
- linked original `RawInput`
- linked `CommandProposal`, if any
- unresolved questions
- tool/capability observations
- resolved references
- relevant reasoning trace summaries
- selected `CurrentContext`

Reconstruction steps:

1. Load active `AgentSession` for the user, if any.
2. Determine whether the current raw input should route to that session.
3. Load the current `DraftProposal`.
4. Load original evidence and recent answer evidence linked to the session.
5. Load pending question state.
6. Load observations from previous capability/tool invocations.
7. Rebuild resolved context from persisted ids and status summaries.
8. Build `CurrentContext` for the next AI or deterministic step.

Rules:
- Reconstructed `WorkingMemory` must be equivalent enough to continue safely after restart.
- Any information needed to continue must be persisted outside `WorkingMemory`.
- Diagnostic prose may explain behavior, but C# must not infer domain meaning from diagnostic prose.

## Tool And Capability Invocation Records

Each capability invocation should create a durable invocation record. Each result should create an observation.

Suggested object:

```text
AgentInvocation
- id
- agentSessionId
- draftProposalId
- rawInputId
- sequence
- capability
- actor
- startedAtUtc
- completedAtUtc
- status
- inputSummary
- inputJson
- outputSummary
- outputJson
- diagnosticsJson
- error
- aiModel
- tokenUsageJson
- latencyMs
```

Actors:
- `csharp`
- `ai`
- `user`
- `tool`

Invocation examples:
- `evidence.intake`
- `context.last_run.resolve`
- `ai.run_update.extract`
- `ai.patch_analysis`
- `deterministic.complete`
- `deterministic.validate`
- `proposal.create`
- `tool.log_run.commit`

Tool results are persisted as observations, not as hidden facts.

Suggested observation:

```text
AgentObservation
- id
- agentSessionId
- invocationId
- observedAtUtc
- observationType
- subjectType
- subjectId
- status
- summary
- payloadJson
```

Examples:
- context resolver found no last run
- context resolver resolved run id
- AI extracted structured run fields
- validation failed because duration is missing
- proposal was created
- proposal was accepted
- commit tool succeeded

Relationship to `ReasoningTraceEvent`:
- `ReasoningTraceEvent` is developer-facing observability.
- `AgentInvocation` / `AgentObservation` are reconstructable orchestration state.
- A trace event may be generated from each invocation/observation, but trace events should not be the source used to continue business flow.

## User Question And Answer Routing

C# must route user answers to active sessions before fresh AI extraction.

Routing order:

1. Store the new user message as immutable `RawInput`.
2. Find active `AgentSession` for the user.
3. If session is waiting for an answer, evaluate deterministic routing hints.
4. If the answer matches the expected shape, attach the raw input to the session and continue the session.
5. If the answer is ambiguous, build `CurrentContext` and ask AI to interpret it against the active question.
6. If the message clearly starts a new unrelated task, either ask whether to abandon/switch or create a new session according to product rules.
7. Only when no active session claims the input should fresh AI extraction run.

Question state should include:

```text
AgentQuestion
- id
- agentSessionId
- draftProposalId
- questionText
- expectedAnswerKind
- expectedAnswerSchemaJson
- askedAtUtc
- answeredAtUtc
- answerRawInputId
- status
- doNotAskAgainKey
```

Expected answer kinds:
- `yes_no`
- `select_candidate`
- `provide_missing_value`
- `confirm_conversion`
- `freeform_clarification`

Answer examples:
- `Yes` answers `confirm_conversion`.
- `No` rejects or abandons the proposed continuation.
- `That one` may answer `select_candidate` only if candidate context is active.
- `950` may answer `provide_missing_value` only when the active question asked for calories.

Must not:
- Treat short answers as standalone captures when an active matching question exists.
- Let AI decide which session owns the answer without C# routing constraints.
- Use full chat history to guess routing.

## Session Expiration And Abandonment

Sessions must be bounded.

Recommended defaults:
- `waiting_for_user`: expires after 24 hours for daily logging tasks.
- `awaiting_confirmation`: expires after 24-72 hours depending on confidence and domain.
- `active` without waiting state: expires after a short idle window, such as 30 minutes.

Expiration behavior:
- Mark `AgentSession.status = expired`.
- Mark open questions as expired.
- Leave `RawInput`, `DraftProposal`, `CommandProposal`, invocations, observations, and traces intact for audit.
- Do not delete real user evidence.
- Do not create proposals from expired sessions.

Abandonment behavior:
- User explicitly says cancel/no/stop, or starts a clearly unrelated task and confirms switching.
- Mark `AgentSession.status = abandoned`.
- Mark active draft as abandoned or failed according to draft status model.
- Keep evidence immutable.

Reactivation:
- A user may resume an expired or abandoned session only through an explicit action in a future UI.
- Natural chat should not silently revive old sessions.

## Relationships To Existing Objects

### RawInput

Role:
- Immutable evidence.

Relationship:
- `AgentSession.rootRawInputId` points to the first evidence item.
- `AgentSession.latestRawInputId` points to the newest evidence item.
- Questions and answers refer to `RawInput` ids.
- Invocations and observations may reference the raw input that triggered them.

Rule:
- Every user answer becomes a new `RawInput`.

### DraftProposal

Role:
- Persistent evolving proposal state.

Relationship:
- `AgentSession.currentDraftProposalId` points to the active draft.
- A session may have one primary draft in v1.
- Future versions may support child drafts or branch history.

Rule:
- The draft holds proposed structured facts, narrative, unmapped information, validation state, and resolved context summaries.
- The session holds orchestration state around the draft.

### CommandProposal

Role:
- Confirmable proposal produced from a ready draft.

Relationship:
- `AgentSession.currentCommandProposalId` points to the pending or final command proposal.
- Proposal accepted/rejected updates session status.

Rule:
- AI never creates committed entries directly.
- Confirmation still invokes deterministic commit tools.

### ReasoningSession

Role:
- Observability record for one reasoning run or interaction.

Relationship:
- Multiple `ReasoningSession` rows may belong to one `AgentSession`.
- Each user turn can create a new `ReasoningSession` while continuing the same `AgentSession`.

Rule:
- `ReasoningSession` explains what happened.
- `AgentSession` decides what should happen next.

### ReasoningTraceEvent

Role:
- Developer-facing event log.

Relationship:
- Trace events may reference `AgentSession`, invocation ids, draft ids, proposal ids, and raw input ids.
- They may be derived from `AgentInvocation` and `AgentObservation`.

Rule:
- Trace events are not authoritative orchestration state.

### WorkingMemory

Role:
- Transient in-process reasoning state.

Relationship:
- Built from `AgentSession`, `DraftProposal`, evidence, observations, resolved context, and current input.

Rule:
- If the server restarts, `WorkingMemory` disappears and is rebuilt.

## Example: No Last Run, User Says Yes

Turn 1:

User:

`Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.`

C#:
- Stores raw input.
- Creates `AgentSession`.
- Creates or enriches `DraftProposal` as `run.update`.
- Resolves `last run`.
- Context resolution returns missing.
- Stores observation: no previous run found.
- Asks: `I could not find a previous run to update. Do you want to log this as a new run?`
- Stores `AgentQuestion` with expected kind `confirm_conversion`.
- Sets session status `waiting_for_user`.

Turn 2:

User:

`Yes`

C#:
- Stores `Yes` as new `RawInput`.
- Finds active `AgentSession`.
- Routes `Yes` to `AgentQuestion` before fresh AI extraction.
- Rebuilds `WorkingMemory`.
- Uses original evidence plus yes answer.
- Converts draft from `run.update` to `run.create`.
- Creates `CommandProposal`.
- Sets session status `awaiting_confirmation`.

Reasoning trace should show:
- original `run.update`
- context resolution failed: no last run
- clarification asked
- user answered yes
- converted to `run.create`

## Example: Phone Reload

State before reload:
- User is on iPhone.
- Session is `waiting_for_user`.
- Last assistant question is active.

After reload:
- UI loads pending session state.
- The next message is sent normally as a new raw input.
- C# routes it to the active `AgentSession`.
- No in-memory state is required.

## Example: Server Restart

Before restart:
- `WorkingMemory` exists only in process.
- `AgentSession`, `DraftProposal`, question, invocations, observations, and evidence are persisted.

After restart:
- `WorkingMemory` is rebuilt from persistent rows.
- User answer routing still works.
- Reasoning trace continues with new events.

## CurrentContext Interaction

`ContextBuilder` should use `AgentSession` as its first routing input.

When an active session exists, CurrentContext should prioritize:

1. Current message and raw input id.
2. AgentSession state.
3. Active question.
4. Active DraftProposal.
5. Original evidence.
6. Observations from prior invocations.
7. Resolved references.
8. Pending proposal.
9. Relevant committed entries.
10. Capability manifest subset.

This allows AI to interpret answers against the correct task without receiving full chat history.

## Open Questions

- Should `AgentInvocation` and `ReasoningTraceEvent` be separate tables or one table with separate projections?
- Should v1 allow more than one active session per user?
- How should the UI display active sessions without adding noise to daily logging?
- Should expired sessions be visible in the Reasoning Inspector?
- What is the exact default expiration duration for Personal use?
- Should `AgentQuestion` be embedded in `AgentSession.stateJson` for v1 or stored as a first-class table immediately?
- How should session switching work when the user starts a new unrelated task while another session is waiting?

## Recommended v1 Slice

Implement the smallest useful slice:

1. Add `AgentSession` with one active session per user.
2. Persist active question state for `confirm_conversion`.
3. Link session to `DraftProposal`, root `RawInput`, latest `RawInput`, and `CommandProposal`.
4. Route yes/no answers to active sessions before fresh AI extraction.
5. Persist minimal invocation/observation records for:
   - evidence intake
   - context resolution
   - clarification ask
   - clarification answer
   - proposal creation
6. Surface session id in reasoning observability.

Do not implement broad memory, coaching, recommendations, or multi-domain orchestration in the first slice.
