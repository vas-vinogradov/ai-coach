# Capture Pipeline v2

Status: Superseded

Superseded by: `docs/architecture/reasoning-engine-v1.md`

Note: The fixed pipeline mental model has been replaced by an iterative `WorkingMemory` / `DraftProposal` reasoning engine. This document is retained for historical context, but `reasoning-engine-v1.md` is the current architecture direction for AI-assisted capture.

This document defines the future Roadmap80 capture pipeline before implementation. It is a design target, not current behavior.

The central object in v2 is `DraftProposal`. Evidence creates or enriches a draft. AI extraction, context resolution, patch analysis, deterministic completion, validation, and clarification all enrich the same draft until it is ready to propose, blocked, or abandoned. `CanonicalProposal` may still exist as an AI output shape, but it is not the persistent working object.

## Core Rules

- AI interprets meaning.
- C# stores, resolves context, merges, completes exact values, validates, and commits.
- User confirms truth.
- Original evidence is immutable.
- No meaningful information may be silently discarded.
- C# must not infer meaning from prose.
- AI must never commit directly.
- Timeline projection uses the entry's occurred timestamp, not "today."
- The pipeline may iterate until the proposal is internally consistent. AI never modifies committed data directly; it only enriches the `DraftProposal`. Every iteration consumes immutable evidence and produces a richer draft.

## Pipeline Shape

The pipeline is not a single pass. It is an orchestrated loop:

Evidence -> AI extraction/patch analysis -> context resolution -> merge/completion -> validation -> clarification

The loop continues until one of these is true:

- The draft is ready to become a confirmable proposal.
- The draft is blocked because safe completion is impossible.
- The maximum clarification attempt count is reached.

`WorkingMemory` holds transient state for the current pass. `DraftProposal` is persisted and survives reloads, restarts, and clarification attempts.

## Stage Confidence and Diagnostics

Each pass records diagnostics that can be used for debugging, proposal transparency, and smoke verification:

- Extraction confidence: AI confidence that it understood the capability, target, structured fields, narrative, and unmapped information.
- Context resolution confidence: C# confidence that each AI-identified reference was resolved to the correct deterministic object or candidate set.
- Patch confidence: AI confidence that a context-aware update, copy, append, or deletion instruction is represented correctly.
- Completion diagnostics: C# report of merged fields, completed values, conflicts, safe warnings, and unsafe save blockers.
- Validation result: C# outcome category, field-level errors, warnings, and save-anyway eligibility.

Diagnostics enrich `DraftProposal`. They must not become a hidden source of truth, and C# must not use diagnostic prose to infer domain values.

## Stage 1: Evidence Intake

Actor: C#

Responsibility: Accept user input, store it as immutable evidence, and create or enrich a `DraftProposal`.

Inputs:
- Chat text
- Image evidence metadata
- Manual form values
- Clarification answers

Outputs:
- `RawInput`
- `RawInputAttachment`
- evidence correlation id
- new or updated `DraftProposal`

Must not:
- Infer intent
- Parse health values from prose
- Modify previous evidence
- Drop text fragments

Failure behavior:
- Reject malformed transport input.
- Preserve any successfully received evidence.
- Return a technical error if storage fails.
- If draft creation/enrichment fails after evidence storage, retain the evidence and return a recoverable draft error.

## Stage 2: Initial AI Extraction

Actor: AI

Responsibility: Interpret the latest evidence and produce an initial semantic state that C# can merge into the `DraftProposal`.

Inputs:
- Raw evidence
- current `DraftProposal`, if one exists
- `WorkingMemory`
- Capability manifest
- Current timestamp
- Semantic boundary instructions

Outputs:
- `CanonicalProposal`
- draft enrichment instructions
- `ClarificationQuestion[]`
- confidence
- extraction diagnostics

Must not:
- Commit entries
- Invent facts not grounded in evidence
- Use unavailable capabilities
- Discard meaningful fragments
- Modify committed data

Failure behavior:
- Return clarification when required facts are missing.
- Return unsupported for out-of-scope requests.
- C# records failure diagnostics without committing.
- C# persists the draft with extraction diagnostics when useful for recovery.

## Stage 3: Context Resolution Service

Actor: C#

Responsibility: Resolve explicit context references deterministically whenever a draft needs references resolved.

Inputs:
- `DraftProposal`
- target hints from AI
- reference intents from AI
- existing logs
- recent timeline index
- user/session context

Outputs:
- `ResolvedContext`
- context resolution confidence
- candidate references

Must not:
- Decide semantic meaning from raw text
- Guess target entity from prose not already extracted by AI
- Change committed logs
- Invent entry ids

Service examples:
- `last run`
- `yesterday's breakfast`
- `Monday's meal`
- `next planned run later`

Rules:
- AI identifies reference intent.
- C# resolves references deterministically.
- AI never invents entry ids.
- The orchestrator may call `ContextResolver` multiple times during one draft lifecycle.
- Resolved objects are attached to `WorkingMemory` for the current pass and summarized into `DraftProposal` diagnostics when needed.

Failure behavior:
- If context is ambiguous, return candidate matches and require clarification.
- If context is missing, return a clear unresolved-context diagnostic.
- If confidence is low, preserve candidate references and route to clarification.

## Stage 4: Context-Aware AI Patch Analysis

Actor: AI

Responsibility: Compare the draft, immutable evidence, and resolved context, then explain how the draft should be enriched.

Inputs:
- `DraftProposal`
- `ResolvedContext`
- original immutable evidence
- `WorkingMemory`

Outputs:
- `PatchAnalysis`
- draft enrichment instructions
- additional structured fields
- narrative updates
- unmapped information
- clarification questions
- patch confidence

Must not:
- Commit
- Override real logs directly
- Drop conflicting information
- Invent resolved targets

Failure behavior:
- If patch intent is unclear, ask a clarification question.
- If context conflicts with evidence, preserve both in diagnostics.
- If patch confidence is low, route to deterministic validation and clarification instead of proposal.

## Stage 5: Context Merge & Deterministic Completion

Actor: C#

Responsibility: Merge AI extraction, context, patch analysis, and previous attempts into the persisted `DraftProposal`.

Inputs:
- `CanonicalProposal`, if this pass produced one
- `PatchAnalysis`
- `ResolvedContext`
- existing `DraftProposal`
- `WorkingMemory`

Outputs:
- updated `DraftProposal`
- `CompletionDiagnostics`

Must not:
- Infer new semantic facts from prose
- Silently overwrite structured values
- Lose narrative or unmapped fragments

Failure behavior:
- Preserve all versions in diagnostics.
- Mark conflicts for validation or clarification.
- If exact deterministic completion is impossible, defer to clarification.

## Stage 6: Validation

Actor: C#

Responsibility: Validate the draft against capability and tool contracts, then route the pipeline based on outcome.

Inputs:
- `DraftProposal`
- capability schema
- deterministic tool validation rules

Outputs:
- `ValidationResult`
- validation outcome

Must not:
- Repair semantic meaning from prose
- Commit
- Ask vague questions

Outcome categories:
- `valid`: The draft satisfies schema and deterministic tool validation, but may still need proposal persistence. Route to Proposal.
- `complete`: The draft has enough internally consistent information to propose, possibly with safe warnings. Route to Proposal with diagnostics.
- `missing`: Required information is absent. Route to Clarification unless safe save-anyway is allowed.
- `ambiguous`: More than one interpretation or target is plausible. Route to ContextResolver or Clarification.
- `conflict`: Evidence, prior draft state, or resolved context disagree. Route to Clarification or blocked state if unsafe.
- `invalid`: Values violate deterministic constraints. Route to Clarification when fixable; otherwise block.

Failure behavior:
- Produce field-specific errors.
- Identify safe "save anyway" cases.
- Route unsafe cases to clarification.

## Stage 7: Clarification Orchestrator

Actor: C# + AI + User

Responsibility: Orchestrate repeated pipeline passes until the draft is ready, blocked, or reaches the maximum attempt count.

Inputs:
- `DraftProposal`
- `WorkingMemory`
- `ValidationResult`
- previous questions
- user answer as new evidence

Outputs:
- updated `DraftProposal`
- new `RawInput` for each answer
- next `CanonicalProposal` or final proposal

Rules:
- `DraftProposal` stores accumulated context across attempts.
- Maximum clarification attempts: 3.
- Never ask the same question twice.
- Always allow "save anyway" when safe.
- Every clarification answer becomes new immutable evidence.
- Re-run the pipeline using accumulated draft context.
- The orchestrator may iterate: Evidence -> AI extraction/patch analysis -> context resolution -> merge/completion -> validation -> clarification.

Must not:
- Mutate original evidence
- Discard prior draft context
- Loop indefinitely

Failure behavior:
- After 3 attempts, present the best safe draft plus unresolved diagnostics.
- If unsafe, block commit and explain why.

## Stage 8: Proposal

Actor: C#

Responsibility: Convert a valid or complete `DraftProposal` into a confirmable proposal.

Inputs:
- valid `DraftProposal`
- canonical proposal JSON
- mapped deterministic payload

Outputs:
- `CommandProposal`
- proposal card model

Must not:
- Commit
- Hide unmapped information
- Convert proposal into timeline entry before confirmation

Failure behavior:
- If persistence fails, evidence remains stored and no commit happens.
- If mapping fails, return validation diagnostics.
- The `DraftProposal` remains available for retry or diagnosis.

## Stage 9: Confirmation

Actor: User

Responsibility: Confirm or reject the proposal as true.

Inputs:
- proposal card
- structured fields
- narrative
- unmapped information
- validation warnings

Outputs:
- confirm
- reject
- clarification/edit answer

Must not:
- Bypass proposal review for AI-created entries
- Commit by viewing the card

Failure behavior:
- Reject leaves evidence and proposal audit trail.
- Confirm on stale/non-proposed item returns a clear non-success response.

## Stage 10: Commit Tool

Actor: C#

Responsibility: Validate and write committed logs deterministically.

Inputs:
- confirmed proposal
- deterministic payload
- user id

Outputs:
- committed log row
- proposal status update

Must not:
- Call AI
- Infer missing semantic values from prose
- Mutate unrelated entries

Failure behavior:
- Mark proposal failed if validation or commit fails.
- Keep evidence and proposal payload for audit.

## Stage 11: Timeline Projection

Actor: C#

Responsibility: Project committed entries into Recent/Timeline views.

Inputs:
- committed logs
- occurred timestamps
- status/origin fields

Outputs:
- Recent entries
- timeline groups
- daily projections

Must not:
- Use "today" as a proxy for occurred time
- Show deleted entries as active
- Mix friction/product feedback into health timeline

Failure behavior:
- Empty projection is safe.
- Invalid/missing occurred timestamps should surface diagnostics rather than invent dates.

## Proposed Data Objects

### WorkingMemory

Purpose: In-process orchestration state for one pipeline pass or clarification turn.

Persistence: Transient only. It may be rebuilt from persisted draft/evidence, but it is not the audit record.

Fields:
- `currentRawInput`
- `accumulatedEvidence`
- `resolvedObjects`
- `currentDraft`
- `previousQuestions`
- `diagnostics`
- `currentTimestampUtc`

### CanonicalProposal

Purpose: AI's semantic capture output shape for one pass. It can enrich a `DraftProposal`, but it is not the durable working object.

Fields:
- `capability`
- `target`
- `structuredFields`
- `narrative`
- `unmappedInformation`
- `clarificationQuestions`
- `confidence`
- `plannerSource`
- `referenceIntents`
- `diagnostics`

### DraftProposal

Purpose: Persistent accumulated proposal state across evidence, extraction, context resolution, completion, validation, and clarification attempts.

Fields:
- `draftId`
- `userId`
- `capability`
- `target`
- `evidenceIds`
- `structuredFields`
- `narrative`
- `unmappedInformation`
- `resolvedContext`
- `patchAnalysis`
- `completionDiagnostics`
- `validationResult`
- `extractionConfidence`
- `contextResolutionConfidence`
- `patchConfidence`
- `askedQuestions`
- `clarificationAttemptCount`
- `status`
- `createdAtUtc`
- `updatedAtUtc`

### ResolvedContext

Purpose: C#-resolved references and candidate targets.

Fields:
- `targetKind`
- `targetId`
- `candidateTargets`
- `selectionReason`
- `ambiguities`
- `contextTimestampUtc`
- `confidence`

### PatchAnalysis

Purpose: AI's interpretation of how a draft modifies an existing context target.

Fields:
- `operation`
- `fieldsToSet`
- `fieldsToAppend`
- `fieldsToClear`
- `conflicts`
- `narrativePatch`
- `unmappedInformation`
- `confidence`

### CompletionDiagnostics

Purpose: Deterministic merge/completion report.

Fields:
- `completedFields`
- `missingFields`
- `conflictingFields`
- `defaultedFields`
- `unsafeToSaveReasons`
- `safeToSaveWarnings`

### ValidationResult

Purpose: Deterministic validation result before proposal or commit.

Fields:
- `outcome`
- `isValid`
- `canSaveAnyway`
- `errors`
- `warnings`
- `fieldResults`

### ClarificationQuestion

Purpose: A precise user question that resolves one or more blocked fields.

Fields:
- `questionId`
- `text`
- `fieldPaths`
- `reason`
- `alreadyAsked`
- `answerEvidenceId`

## Examples

### 1. Run Update

Input:

`Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.`

Expected flow:
- Evidence intake creates or enriches a `DraftProposal`.
- AI extracts `capability = entry.update` and `target = run`.
- AI identifies reference intent: `last run`.
- AI sets draft structured fields: `distanceMi = 4.0`, `avgHr = 140`, `maxHr = 154`, and `rpe = 4`.
- AI writes narrative: `Maintained 4.5 mph for most of the run, increasing to 5.4 mph during the final 0.25 miles.`
- C# resolves "last run" to a run log id through `ContextResolver`.
- C# merges resolved context, structured fields, and narrative into the persisted draft.
- Validation returns `complete` or `valid`.
- User confirms.
- Commit tool updates the run.

### 2. Same Breakfast As Yesterday

Input:

`Same breakfast as yesterday.`

Expected flow:
- Evidence intake creates or enriches a `DraftProposal`.
- AI extracts `capability = meal.log`.
- AI identifies reference intent: yesterday's breakfast.
- C# resolves yesterday's breakfast candidates by occurred timestamp.
- If exactly one breakfast exists, resolved context is attached to `WorkingMemory` and summarized into the draft.
- AI patch analysis enriches the draft by copying the prior meal fields.
- Validation routes the draft to Proposal when complete.
- User confirms before commit.

Failure behavior:
- If no breakfast exists yesterday, ask a clarification.
- If multiple candidates exist, ask which one.

### 3. Same Breakfast As Yesterday But With Extra Bread

Input:

`Same breakfast as yesterday but with extra bread.`

Expected flow:
- Evidence intake creates or enriches a `DraftProposal`.
- AI extracts `capability = meal.log`.
- AI identifies reference intent: yesterday's breakfast.
- AI preserves patch narrative: `with extra bread`.
- C# resolves yesterday's breakfast.
- AI patch analysis enriches the draft with the extra bread modification.
- C# validates calories/macros if present.
- If nutrition cannot be exactly completed, ask clarification or allow safe save with narrative.

### 4. Not Like Yesterday, But Better

Input:

`I had breakfast not like yesterday, but better.`

Expected flow:
- Evidence intake creates or enriches a `DraftProposal`.
- AI extracts likely `capability = meal.log`.
- AI detects insufficient structured meal information.
- C# may resolve yesterday's breakfast only as negative context, not as a source to copy.
- Clarification asks what breakfast was.

Failure behavior:
- Do not copy yesterday's breakfast.
- Do not infer "better."
- Save anyway may be allowed only as a low-detail meal note if the user confirms.

## Open Implementation Questions

- Should `DraftProposal` be stored in the same table family as `CommandProposal` or as a separate draft table?
- Should clarification attempt count be per draft or per field path?
- How should "save anyway" be represented in audit data?
- Should `ResolvedContext` snapshot the referenced entry values to protect against later edits?
- What is the minimal capability schema format for v2?
- Should context resolution support fuzzy time windows beyond exact occurred dates?
- How should conflicting AI patch analyses be surfaced in the UI?

## Recommended Next Implementation Slice

1. Add `DraftProposal` persistence and API contracts without changing commit behavior.
2. Add a `WorkingMemory` service that rebuilds transient orchestration state from current evidence and persisted drafts.
3. Add a `ContextResolver` service for explicit reference intents such as "last run," "yesterday's breakfast," "Monday's meal," and future planned items.
4. Wire one end-to-end v2 slice for `run.update`, including AI extraction, context resolution, merge/completion, validation, clarification routing, proposal creation, confirmation, and deterministic commit.
