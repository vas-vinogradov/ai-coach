# Reasoning Engine v1

Status: Accepted / Frozen

Freeze date: 2026-07-01

This is the current architecture direction and source of truth for Roadmap80 AI-assisted capture.

This document defines the future Roadmap80 capture architecture as a reasoning engine. It supersedes the mental model of a fixed parser pipeline.

Roadmap80 is not a sequence of parsers. It is a deterministic reasoning engine that collaborates with AI to transform immutable evidence into trustworthy committed facts.

The engine owns orchestration. AI provides semantic understanding. The user remains the source of truth.

## Core Principles

- Evidence is immutable.
- Drafts evolve.
- Context is resolved, never invented.
- AI interprets meaning.
- C# owns orchestration.
- C# owns persistence.
- C# owns deterministic execution.
- AI never commits.
- If AI is disabled or unavailable, evidence is stored but no semantic proposal is created.
- Every iteration enriches the current draft.
- No meaningful information is silently discarded.

## Main Runtime Objects

### WorkingMemory

Responsibility: Holds the active reasoning state for the current user interaction, clarification turn, or orchestration loop.

Lifetime: Transient. It exists in process while the engine is handling an interaction and can be rebuilt from persisted evidence and draft state.

Ownership: C#.

Contains:
- Evidence
- Current `DraftProposal`
- Resolved Context
- Diagnostics
- Clarification history
- Capability state
- Iteration count

Must not:
- Become the durable audit record.
- Invent facts that are not in evidence, resolved context, or deterministic completion.
- Hide uncertainty from the draft or proposal.

### DraftProposal

Responsibility: Represents the evolving proposal that eventually becomes a `CommandProposal`.

Lifetime: Persistent. It survives reloads, process restarts, and clarification attempts.

Ownership: C# persists and updates it. AI may propose enrichments, but never owns the durable state.

Contains:
- Capability and target
- Evidence references
- Structured fields
- Narrative
- Unmapped information
- Resolved context summaries
- Completion diagnostics
- Validation results
- Clarification history
- Status

Must not:
- Commit facts by itself.
- Lose previous evidence or meaningful unmapped information.
- Treat AI confidence as truth.

### ResolvedContext

Responsibility: Represents deterministic references resolved by C# services.

Lifetime: Transient in `WorkingMemory`, optionally summarized or snapshotted into `DraftProposal` for audit and repeatability.

Ownership: C#.

Examples:
- The entry id for `last run`
- Candidate meals for `yesterday's breakfast`
- A referenced calendar item
- A future planned workout

Must not:
- Be invented by AI.
- Resolve ambiguous references without surfacing ambiguity.
- Change committed data.

### CanonicalProposal

Responsibility: AI output shape for semantic understanding during one reasoning iteration.

Lifetime: Ephemeral. It may be stored as diagnostic JSON, but it is not the engine's working object.

Ownership: AI produces it. C# validates, maps, and merges it into `DraftProposal`.

Contains:
- Capability
- Target
- Structured fields
- Narrative
- Unmapped information
- Reference intents
- Clarification questions
- Confidence

Must not:
- Be treated as committed truth.
- Contain invented database ids.
- Drop meaningful evidence fragments.

### ValidationResult

Responsibility: Deterministically reports whether the current draft can proceed.

Lifetime: Recomputed each iteration and stored on the draft when useful for audit.

Ownership: C#.

Typical outcomes:
- `valid`
- `complete`
- `missing`
- `ambiguous`
- `conflict`
- `invalid`

Must not:
- Repair semantic meaning from prose.
- Commit data.
- Replace user confirmation.

### CompletionDiagnostics

Responsibility: Explains what deterministic completion did or could not do.

Lifetime: Recomputed during merge/completion and stored on the draft for transparency.

Ownership: C#.

Examples:
- Completed exact unit conversions from structured values.
- Preserved narrative because exact nutrition was unknown.
- Detected a conflict between evidence and prior draft state.
- Marked a draft safe to save with warnings.

Must not:
- Extract domain meaning from raw prose.
- Silently fill uncertain facts.

### PatchAnalysis

Responsibility: AI interpretation of how new evidence changes an existing draft or resolved context.

Lifetime: Per iteration. Important patch analysis can be summarized into the draft.

Ownership: AI produces it. C# decides whether and how to merge it.

Examples:
- Append notes to the last run.
- Copy yesterday's breakfast and add extra bread.
- Replace meal calories with a corrected number.
- Treat yesterday's meal as negative context, not a source to copy.

Must not:
- Modify committed entries directly.
- Choose database ids.
- Override validation.

### ClarificationQuestion

Responsibility: A precise question that can move the draft toward a proposal.

Lifetime: Stored with the draft to avoid repeated questions and to preserve the reasoning trail.

Ownership: AI may propose wording. C# owns question identity, repeat detection, attempt limits, and routing.

Must not:
- Ask the same question twice.
- Ask vague questions when field-specific uncertainty exists.
- Block safe save-anyway paths.

## Orchestrator

The orchestrator is the engine.

It is responsible for:
- Deciding which capability to invoke next.
- Maintaining `WorkingMemory`.
- Determining whether more information is required.
- Stopping when the proposal is internally consistent.

The orchestrator is an iterative state machine, not a pipeline. It does not assume a fixed order of services. It advances the draft based on events, current state, available evidence, diagnostics, and validation outcomes.

Conceptual flow:

```text
while (!ReadyToPropose)
{
    Acquire evidence

    Invoke AI when semantic understanding is required

    Resolve context services

    Invoke AI again if context changes semantic interpretation

    Merge into DraftProposal

    Run deterministic completion

    Validate

    Decide:
        propose
        clarify
        fail
}
```

The orchestrator may loop several times for one user-facing interaction. Each loop consumes immutable evidence and produces a richer `DraftProposal`.

The orchestrator must not:
- Treat AI output as final.
- Commit directly without confirmation.
- Let services control the flow.
- Infer meaning from prose in C#.
- Continue indefinitely.

## Capability Services

Capability services are tools the orchestrator may invoke. The orchestrator decides when to call them and how their results affect `WorkingMemory`.

Services never orchestrate.

### ContextResolver

Resolves AI-identified references into deterministic objects or candidate sets.

Examples:
- `last run`
- `yesterday's breakfast`
- `Monday's meal`
- `next planned run later`

### HistoryService

Retrieves recent committed facts, draft history, and proposal history for deterministic context.

### FoodDatabase

Provides structured food information when exact lookup is available.

### WorkoutHistory

Provides previous workout entries, trends, and comparable sessions for context resolution.

### Planner

Provides access to planned future items when Roadmap80 later supports planned workouts or meals.

### Calendar

Provides calendar context when future integrations need time-based references.

### NutritionLookup

Looks up deterministic nutrition values when a food item and quantity are sufficiently structured.

### Future Integrations

Future services may include wearable imports, route history, grocery data, recipes, or training plans. They remain capability services, not orchestrators.

## AI Responsibilities

AI is responsible only for:
- Semantic understanding
- Reference interpretation
- Patch interpretation
- Clarification wording
- Preserving narrative
- Identifying uncertainty

AI is never responsible for:
- Database queries
- Choosing ids
- Deterministic calculations
- Validation
- Persistence
- Commit

AI may say what a reference appears to mean, such as `last run` or `same breakfast as yesterday`. C# must resolve that reference.

## C# Responsibilities

C# owns:
- Orchestration
- State machine
- `WorkingMemory`
- Context resolution
- Deterministic completion
- Validation
- Proposal persistence
- Commit

C# may parse already-structured values, perform explicit unit conversions, validate schemas, and call deterministic services. C# must not infer user intent or domain facts from prose.

C# must not fall back to regex or keyword matching when AI is disabled or unavailable. In that case the engine stores the raw input as immutable evidence, reports that AI interpretation is unavailable, records diagnostics with `fallbackUsed = false`, and creates no proposal.

## State Diagram

The engine states are event-driven.

### CollectingEvidence

Purpose: Receive immutable evidence and attach it to a new or existing draft.

Transitions:
- Evidence received -> `Analyzing`
- Evidence storage failed -> `Failed`

### ResolvingContext

Purpose: Resolve references identified by AI or required by the draft.

Transitions:
- Context resolved -> `Analyzing`
- Ambiguous context -> `Clarifying`
- Missing required context -> `Clarifying` or `Failed`

### Analyzing

Purpose: Use AI semantic understanding and patch analysis when meaning is required.

Transitions:
- Semantic output available -> `ResolvingContext` or deterministic merge/completion
- Low confidence -> `Clarifying`
- Unsupported request -> `Failed`

### Clarifying

Purpose: Ask precise user questions or offer safe save-anyway options.

Transitions:
- User answers -> `CollectingEvidence`
- User chooses save anyway -> `ReadyToPropose`
- Max attempts reached with safe draft -> `ReadyToPropose`
- Max attempts reached with unsafe draft -> `Failed`

### ReadyToPropose

Purpose: Draft is internally consistent enough to become a confirmable proposal.

Transitions:
- Proposal persisted -> `AwaitingConfirmation`
- Proposal persistence failed -> `Failed`

### AwaitingConfirmation

Purpose: User reviews the proposal and decides whether it is true.

Transitions:
- User confirms -> commit tool runs
- User rejects -> `Rejected`
- User edits or clarifies -> `CollectingEvidence`

### Committed

Purpose: Deterministic commit succeeded.

Transitions:
- Timeline projection refreshes from committed facts.

### Rejected

Purpose: User rejected the proposal.

Transitions:
- New evidence may start a new draft or enrich a different draft.

### Failed

Purpose: The engine cannot safely proceed.

Transitions:
- User provides new evidence -> `CollectingEvidence`
- Operator/developer fixes technical failure -> retry from persisted draft/evidence when possible

## Examples

### 1. Update Last Run

Input:

`Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.`

Iteration 1:
- `WorkingMemory.evidence` contains the raw input.
- `WorkingMemory.currentDraft` is created or selected.
- AI identifies capability `run.update`, reference intent `last run`, structured fields `distanceMi = 4.0`, `avgHr = 140`, `maxHr = 154`, `rpe = 4`, and narrative speed profile.
- `WorkingMemory.diagnostics.extractionConfidence` records confidence and uncertainty.

Iteration 2:
- Orchestrator calls `ContextResolver` for `last run`.
- C# resolves a committed run id or candidate set.
- `WorkingMemory.resolvedContext` receives the resolved run.
- If more than one candidate exists, state moves to `Clarifying`.

Iteration 3:
- AI patch analysis interprets the input as an update to the resolved run, not a generic note.
- C# merges structured fields, target, narrative, and diagnostics into `DraftProposal`.
- Deterministic completion performs only allowed structured conversion or completion.
- Validation returns `complete` or `valid`.
- State moves to `ReadyToPropose`.

### 2. Same Breakfast As Yesterday

Input:

`Same breakfast as yesterday.`

Iteration 1:
- `WorkingMemory.evidence` contains the raw input.
- AI identifies capability `meal.log` and reference intent `yesterday's breakfast`.
- AI does not invent meal fields or ids.

Iteration 2:
- Orchestrator calls `ContextResolver`.
- C# searches committed meals by occurred timestamp and meal type.
- `WorkingMemory.resolvedContext` contains exactly one breakfast or a candidate set.

Iteration 3:
- If one breakfast is resolved, AI patch analysis interprets the new meal as a copy of the prior breakfast.
- C# merges copied structured fields into `DraftProposal` with reference diagnostics.
- Validation returns `complete`.
- State moves to `ReadyToPropose`.

If no breakfast exists or multiple candidates exist, state moves to `Clarifying`.

### 3. Same Breakfast As Yesterday With Extra Bread

Input:

`Same breakfast as yesterday with extra bread.`

Iteration 1:
- `WorkingMemory.evidence` contains the raw input.
- AI identifies capability `meal.log`, reference intent `yesterday's breakfast`, and patch narrative `with extra bread`.
- The draft records that a context-dependent patch is needed.

Iteration 2:
- C# resolves yesterday's breakfast.
- `WorkingMemory.resolvedContext` contains the prior meal or candidates.

Iteration 3:
- AI patch analysis compares the prior meal with the new evidence.
- AI preserves the meaningful change as narrative and structured fields only when known.
- C# merges the copied baseline and extra-bread patch into `DraftProposal`.
- `CompletionDiagnostics` records whether exact calories/macros are known.
- Validation may return `complete`, `missing`, or safe save-anyway depending on available exact nutrition.

### 4. Actually Not Like Yesterday

Input:

`Actually not like yesterday.`

Iteration 1:
- `WorkingMemory.evidence` contains the correction.
- The orchestrator associates it with the current draft if there is an active meal draft.
- AI interprets this as a negative patch against prior context, not as a copy request.

Iteration 2:
- If the draft previously used yesterday's breakfast as context, C# keeps the resolved context for audit but marks it as rejected source context.
- AI identifies that the current meal details are now missing.
- C# merges the negative patch into `DraftProposal` without deleting the evidence trail.

Iteration 3:
- Validation returns `missing`.
- The orchestrator enters `Clarifying` and asks what breakfast was.
- If safe, the user may choose save anyway as a low-detail meal note.

## Open Questions

- Should `DraftProposal` and `CommandProposal` share storage or remain separate tables?
- How much of `WorkingMemory` should be reconstructable from persisted diagnostics?
- Should resolved context snapshot full referenced values or only ids plus timestamps?
- How should the UI display draft iteration history without becoming noisy?
- What is the minimal capability contract needed for AI and services to interoperate?
- How should safe save-anyway be represented in proposal and commit audit data?
- What is the retry model when AI is unavailable after evidence is already stored?
- How should multiple active drafts be selected or disambiguated?
- Should clarification attempt limits be per draft, per field, or per unresolved issue?
- How should future services expose confidence without influencing semantic truth?

## Next Implementation Slice

The smallest implementation that moves the current codebase toward this architecture without a rewrite:

1. Introduce a persisted `DraftProposal` model beside the existing `CommandProposal` flow, but keep current commit tools unchanged.
2. Add a transient `WorkingMemory` service that can build state from raw input, an optional draft, existing proposal data, and diagnostics.
3. Add a narrow `ContextResolver` service for `last run` only.
4. Route one capability through the engine shape: `run.update`.
5. Keep current proposal confirmation and deterministic commit behavior intact.
6. Add diagnostics to proposal cards only for the new slice, keeping existing flows stable.

Do not migrate every capability at once. The first slice should prove that immutable evidence, persistent drafts, transient working memory, deterministic context resolution, AI patch analysis, validation, and confirmation can cooperate for one high-value correction flow.

## Capability Contract

Capabilities are self-describing units the orchestrator can invoke. A capability describes what it needs, what it can produce, whether it may call AI, and how it fails. The orchestrator decides when to invoke capabilities and how to interpret their results.

Contract fields:
- `name`: Stable capability identifier, such as `run.update`, `meal.log`, `context.resolve`, or `proposal.validate`.
- `consumes`: Input objects the capability can read, such as evidence, `WorkingMemory`, `DraftProposal`, `ResolvedContext`, or structured fields.
- `produces`: Output objects or draft enrichments the capability can return, such as `CanonicalProposal`, `PatchAnalysis`, `ResolvedContext`, `CompletionDiagnostics`, `ValidationResult`, or `ClarificationQuestion`.
- `requires`: Preconditions that must be true before invocation, such as available evidence, a selected draft, reference intents, resolved context, or a capability schema.
- `mayCallAI`: Whether the capability is allowed to call AI for semantic understanding, patch interpretation, uncertainty detection, or clarification wording.
- `deterministic`: Whether the capability must produce the same output for the same inputs without AI or external nondeterministic dependencies.
- `failure modes`: Expected non-success outcomes, such as missing input, ambiguous context, unsupported capability, low AI confidence, validation failure, unavailable service, or unsafe-to-save draft.

Capability rules:
- Capabilities do not orchestrate.
- Capabilities do not commit unless they are explicit deterministic commit tools invoked after confirmation.
- AI-enabled capabilities may enrich a draft but must not choose database ids or persist facts.
- Deterministic capabilities may validate, resolve, complete, map, or commit only from explicit structured inputs.
- Every capability result should be representable in the reasoning trace.

## Reasoning Trace

The reasoning trace is the per-iteration diagnostic record of how the engine moved from immutable evidence toward a proposal. It exists for debugging, transparency, smoke testing, and future UI explainability.

Trace event fields:
- `iteration`: Monotonic iteration number within the current draft reasoning session.
- `goal`: The local purpose of the iteration, such as collect evidence, extract meaning, resolve context, analyze patch, complete draft, validate, clarify, propose, or commit.
- `capabilityInvoked`: Capability name, if one was invoked.
- `inputSummary`: Short non-sensitive summary of the inputs used by the iteration.
- `outputSummary`: Short summary of the capability result or state transition.
- `status`: Iteration status, such as started, succeeded, needs clarification, blocked, failed, or skipped.
- `confidence`: AI, context, or patch confidence when applicable.
- `duration`: Time spent in the iteration or capability invocation.
- `diagnostics`: Structured details such as errors, warnings, unresolved references, validation outcomes, safe-save warnings, or service availability.

Trace rules:
- The trace explains reasoning; it is not the source of truth.
- The trace must not be used by C# to infer domain meaning from prose.
- The trace should reference evidence and draft ids rather than duplicating large raw payloads.
- Trace events should make failures inspectable without requiring debugger access.
- User-facing displays may summarize trace events, but detailed diagnostics can remain developer-facing.
