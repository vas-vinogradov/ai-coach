# AI-Assisted Planning

AI-assisted planning is part of the MVP capture system. It helps turn natural logging, correction, deletion, and friction messages into proposals. It is not coaching, recommendation generation, memory, weekly summaries, OCR, or vision.

Roadmap80Coach keeps deterministic commits as the control boundary. AI-assisted planning can improve first-try capture, but it never writes directly to health, capture, or friction log tables.

## Flow

1. Chat text is stored as a `raw_input`.
2. If AI is enabled, `CompositeConversationPlanner` routes every chat message to AI canonical planning.
3. If AI is disabled or unavailable, Roadmap80 stores the raw input as evidence and creates no command proposal.
4. The AI planner decides the workflow and target:
   - log new entry
   - update existing entry
   - delete entry
   - add note to existing entry
   - ask clarification
5. AI returns a `CanonicalProposal`:
   - `capability`
   - `target`
   - `structuredFields`
   - `narrative`
   - `unmappedInformation`
   - `clarificationQuestions`
   - `confidence`
   - `plannerSource`
6. `CanonicalProposalMapper` maps the canonical proposal to an existing deterministic tool payload.
7. The planned command is persisted as a `command_proposal` with `planner_source` and `canonical_proposal_json`.
8. The user must confirm the proposal.
9. The deterministic domain tool validates the payload and performs the commit.

If AI returns a low-confidence result, the planner returns a clarification instead of a proposal.

If AI is disabled, missing an API key, or unavailable, the assistant returns:

`AI interpretation is unavailable, so I saved your message as evidence but did not create a proposal.`

No rule-based semantic fallback runs in the normal chat capture path.

## Boundaries

- AI never inserts committed entries.
- AI never bypasses proposal confirmation.
- AI output is limited to capabilities in `CapabilityRegistry`.
- C# does not use regex or keyword matching to infer intent or domain values from chat text in the normal chat capture path.
- AI disabled/unavailable means evidence-only, no semantic proposal.
- AI payloads still pass through deterministic tool validation.
- Invalid AI payloads fail confirmation and mark the proposal failed.
- The UI displays AI-created proposals as `ai_assisted`; v1 reasoning-engine slices may use an equivalent engine-specific source for diagnostics.
- Proposal cards derive a target title for entry mutations, such as `Update last run`.
- Run updates can include notes, average HR, max HR, RPE, and distance corrections.
- Proposal cards show canonical structured fields, narrative, and unmapped information when available.

## No-Information-Loss Rule

- Structured facts go into `structuredFields`.
- Clean descriptive text goes into `narrative`.
- Meaningful fragments that do not fit structured fields go into `unmappedInformation`.
- The mapper carries narrative and unmapped information into notes/details where the deterministic payload supports it.
- The mapper does not infer structured facts from narrative, notes, unmapped information, or raw text.
- Meaningful user input should never be silently discarded.

## Capabilities

The allowed capability manifest lives in `CapabilityRegistry`:

- `weight.log`
- `run.log`
- `meal.log`
- `capture.log`
- `friction.log`
- `entry.update`
- `entry.delete`

The AI response identifies capability, target, and canonical fields. The mapper creates the existing payload shape. The domain tool remains responsible for deterministic validation and commit.

## Persistence

`command_proposals.planner_source` records the source of each proposal. New chat-created proposals should be AI-assisted or reasoning-engine sourced.

`command_proposals.canonical_proposal_json` stores the canonical proposal for AI-assisted captures when available.
