# CurrentContext v1

Status: Proposed

CurrentContext v1 defines how Roadmap80 selects and packages context for AI-assisted capture. It is a companion design to `reasoning-engine-v1.md`.

Roadmap80 should not send the AI a full memory dump. The engine should build a small, explicit, auditable context package for the current reasoning step. C# decides what context is relevant, why it is included, and how much of it fits. AI uses that package to interpret meaning, preserve information, and identify uncertainty.

## Goals

- Give AI enough context to interpret short or referential messages.
- Preserve immutable evidence ids and draft references.
- Avoid hidden, unbounded chat-history dependence.
- Keep C# responsible for context selection, token budgeting, reference resolution, validation, and persistence.
- Keep AI responsible for semantic interpretation only.

## CurrentContext Object

`CurrentContext` is a transient object assembled by C# for one AI invocation. It may be logged in summarized form for observability, but it is not the durable source of truth. Durable truth remains immutable evidence, `DraftProposal`, `CommandProposal`, committed logs, and reasoning trace events.

Recommended shape:

```text
CurrentContext
- currentMessage
- currentRawInputId
- activeDraft
- lastAssistantQuestion
- originalEvidence
- pendingProposals
- recentRelevantEntries
- resolvedReferences
- userDefaults
- capabilityManifestSubset
- inclusionReasons
- budgetDiagnostics
```

Every included context item should carry:

- stable id when available
- short summary
- timestamp or occurred timestamp when relevant
- reason for inclusion
- confidence or resolution status when applicable

## Included Context

### Current Message

Always include the current user message and its `raw_input` id.

Purpose:
- Let AI interpret the newest evidence.
- Preserve a direct link between interpretation and immutable evidence.

Must not:
- Treat the current message as already true committed data.
- Drop the evidence id.

### Active Draft

Include the active `DraftProposal` when one exists for the current user interaction or clarification loop.

Include:
- draft id
- capability
- target
- status
- structured fields
- narrative
- unmapped information
- previous clarification questions
- validation outcome
- resolved-context summary

Priority: highest after current message.

Purpose:
- Let AI understand whether the user is answering, correcting, rejecting, or enriching an existing draft.

Must not:
- Include unrelated active drafts by default.
- Let AI choose or mutate durable draft ids directly.

### Last Assistant Question

Include the most recent assistant question tied to the active draft.

Purpose:
- Route answers like `Yes`, `No`, `that one`, `not that one`, or `950` to the correct draft.
- Prevent the next user message from being treated as a fresh standalone capture.

Must include:
- question text
- question id if available
- asked timestamp
- draft id
- expected answer shape when known

Must not:
- Ask AI to infer which old question matters from full chat history.

### Original Evidence

Include the original evidence that created or materially shaped the active draft.

Purpose:
- Preserve no-information-loss behavior across clarification turns.
- Support conversions like failed `run.update` -> `run.create` when the user says `Yes`.

Include:
- original raw input id
- source type
- timestamp
- short evidence text or summary
- attachment ids when relevant

Must not:
- Replace original evidence with a lossy summary when exact text matters.

### Pending Proposals

Include pending proposals only when they may affect the current message.

Examples:
- User says `confirm that`, `reject it`, `actually make it 950`.
- There is a pending proposal from the same draft.

Include:
- proposal id
- tool name
- planner source
- status
- short payload summary
- linked draft/raw input id

Must not:
- Include all pending proposals when they are unrelated.
- Ask AI to decide final confirmation. User confirmation remains explicit UI/API behavior.

### Recent Relevant Committed Entries

Include recent committed entries only when relevant to the current capability or identified reference intent.

Examples:
- `update last run` needs recent non-deleted runs.
- `same breakfast as yesterday` needs yesterday meal candidates.
- `same as last time but easier` may need the last relevant workout of the same type.

Include:
- entry id
- entry type
- occurred timestamp
- small structured summary
- origin badge if non-real
- reason for inclusion

Must not:
- Include unrelated old entries.
- Include deleted entries unless the current operation needs audit context.
- Include product friction logs unless the current capability is friction/dev.

### Resolved References

Include references resolved deterministically by C#.

Examples:
- `last run` -> run id and summary
- `yesterday's breakfast` -> meal id or candidate set
- `Monday's meal` -> resolved date and candidates

Include:
- reference phrase
- resolution status: resolved, missing, ambiguous
- resolved ids or candidate ids
- context resolution confidence
- reason for inclusion

Must not:
- Let AI invent database ids.
- Hide ambiguity.

### User Defaults

Include stable user defaults that reduce repeated clarification.

Examples:
- default weight unit
- default distance unit
- preferred timezone
- usual meal labels

Must not:
- Smuggle behavioral coaching or recommendations into capture.
- Override explicit evidence.

### Capability Manifest Subset

Include only the capability definitions relevant to the current reasoning step.

Examples:
- For `update last run`, include `run.update`, `run.create`, and relevant clarification/conversion rules.
- For `same breakfast as yesterday`, include `meal.log` and reference-resolution instructions.
- For `Friction: ...`, include `friction.log` only.

Must not:
- Send every capability and every schema by default if only one or two are relevant.

## Excluded Context

Do not include by default:

- full raw chat history
- unrelated old entries
- deleted entries unless needed for audit
- product friction logs unless current capability is friction/dev
- unrelated pending proposals
- broad health history when a resolved reference is sufficient
- coaching, recommendations, summaries, or memory-like interpretations

Exclusion is a control boundary. If a message requires broader history, C# should add it deliberately, with an inclusion reason and budget diagnostics.

## ContextBuilder Responsibilities

`ContextBuilder` is a C# service owned by the reasoning engine.

It must:
- choose relevant context for the current AI invocation
- enforce the token budget
- summarize entries into compact structured summaries
- include a reason for every context item
- preserve evidence ids, draft ids, proposal ids, and entry ids
- include resolved-reference status and ambiguity
- include active clarification state before fresh extraction
- produce budget diagnostics
- avoid semantic inference from prose

It must not:
- decide user intent from free text
- extract domain values from prose
- invent references
- select context by asking AI to search the database
- send full history as a shortcut
- silently omit meaningful active-draft evidence

Allowed deterministic behavior:
- filter by type, date, user id, status, origin, and existing references
- choose newest non-deleted entries for explicit `last ...` references
- summarize already-structured committed entries
- trim long text with clear truncation diagnostics

## AI Responsibilities

AI receives `CurrentContext` and the current message.

AI should:
- interpret the current message using provided context
- identify whether the message starts a new draft or patches an active draft
- preserve narrative and unmapped information
- use resolved references, but not invent ids
- request clarification if context is insufficient
- call out uncertainty

AI must not:
- query the database
- choose database ids not provided in context
- assume missing context exists
- commit data
- treat deleted or unrelated context as active truth
- use full chat history that was not provided

## Token Budget Strategy

Default envelope should be small. The goal is precise context, not maximal context.

Priority order:

1. Current message and raw input id.
2. Active draft.
3. Last assistant question and clarification state.
4. Original evidence linked to the draft.
5. Resolved references.
6. Pending proposal linked to the draft.
7. Recent relevant committed entries.
8. User defaults.
9. Capability manifest subset.
10. Broader history only when explicitly required.

If the budget is tight:
- never drop current message
- never drop active draft identity
- prefer ids plus structured summaries over long prose
- trim old candidate entries before trimming original evidence
- include truncation diagnostics

Broader history is opt-in. A future orchestrator may request more context after AI identifies a reference intent that cannot be resolved from the default envelope.

## Examples

### User Says "Yes"

Situation:
- Active draft: `run.update`
- Last assistant question: `I could not find a previous run to update. Do you want to log this as a new run?`
- Original evidence: `Update last run - 4.0 miles ...`

Included context:
- current message: `Yes`
- active draft id and status `clarifying`
- last assistant question
- original evidence id and text
- failed resolved reference: `last run` -> missing
- capability subset: `run.update`, `run.create`

Expected AI behavior:
- Interpret `Yes` as an answer to the active draft question.
- Do not treat `Yes` as a standalone message.
- Support conversion from `run.update` to `run.create` using original evidence.

Expected C# behavior:
- Store `Yes` as new evidence.
- Preserve original evidence.
- Convert or ask AI for patch analysis depending on the slice.
- Create a proposal only through deterministic proposal/commit flow.

### Same Breakfast As Yesterday

Message:

`Same breakfast as yesterday.`

Included context:
- current message and raw input id
- capability subset: `meal.log`
- resolved reference intent if already known, otherwise enough user defaults to identify likely meal capability
- recent relevant meals from yesterday, especially breakfast candidates

Excluded:
- full chat history
- old unrelated meals
- run logs and weight logs

Expected AI behavior:
- Identify reference intent: `yesterday's breakfast`.
- Do not invent meal id or nutrition.
- If C# context has one resolved breakfast, patch from that entry.
- If missing or ambiguous, ask clarification.

### Update Last Run

Message:

`Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.`

Included context:
- current message
- capability subset: `run.update`
- resolved reference `last run`, or missing/ambiguous status
- recent non-deleted run candidates if needed

Expected AI behavior:
- Extract structured fields: distance, average HR, max HR, RPE.
- Preserve speed profile in narrative.
- Treat `last run` as a reference intent, not an id.

Expected C# behavior:
- Resolve `last run` deterministically.
- If missing, ask whether to log as new run.
- If resolved, create update proposal after validation.

### Actually Not That One

Message:

`Actually not that one.`

Situation:
- Active draft or clarification is choosing between candidate entries.

Included context:
- current message
- active draft
- last assistant question
- candidate entries with ids and short summaries
- previous selected or proposed candidate

Expected AI behavior:
- Interpret this as a rejection of the current candidate within the active draft.
- Do not start a new generic note.
- Ask which candidate if no alternative is obvious.

Expected C# behavior:
- Preserve the answer as evidence.
- Mark the rejected candidate in draft context.
- Re-run context resolution or clarification.

### Same As Last Time But Easier

Message:

`Same as last time but easier.`

Included context:
- current message
- capability inferred by active draft or surrounding UI state if available
- recent relevant entries of the same likely type
- user defaults
- capability subset for the likely domain

Expected AI behavior:
- Identify reference intent: `last time`.
- Identify patch intent: `easier`.
- If the domain or reference is ambiguous, ask clarification.

Expected C# behavior:
- Resolve candidate entries deterministically.
- Avoid coaching or training recommendations.
- If exact structured fields cannot be completed, preserve `easier` as narrative or ask a targeted clarification.

## Open Questions

- What is the default token budget for local Personal use?
- Should `CurrentContext` be persisted in full, summarized in reasoning trace, or reconstructed on demand?
- How should multiple active drafts be ranked?
- How should the UI expose why a context item was included?
- Should user defaults live in configuration, database rows, or a future profile object?
- Should friction/dev context have a completely separate context builder profile?

## Recommended First Implementation Slice

Implement `ContextBuilder` only for active clarification routing:

1. Current message.
2. Active draft.
3. Last assistant question.
4. Original evidence.
5. Resolved-reference status.
6. Capability subset for `run.update` and `run.create`.

This slice directly supports the existing v1 reasoning-engine clarification flow without introducing broad memory, coaching, or cross-domain context.
