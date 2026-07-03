# Semantic Boundary Audit

## Rule

AI canonical extraction is the only semantic capture path for chat.

C# may:

- parse already-structured JSON values
- convert units when value and unit are already structured
- validate ranges and required fields
- perform technical string cleanup
- run smoke/test helpers

C# must not infer user intent or structured domain values from free text using regex or keyword matching in the normal chat capture path.

## Main Path

`CompositeConversationPlanner` enforces the boundary:

- `Roadmap80:AI:Enabled = true`: route every chat message to `IAiConversationPlanner`
- `Roadmap80:AI:Enabled = false`: store the raw input as immutable evidence and create no command proposal

The canonical AI path is:

1. `OpenAiConversationPlanner`
2. `CanonicalProposal`
3. `CanonicalProposalMapper`
4. existing deterministic domain tool

## Remaining Regex Code

Regex semantic extractors remain in:

- `RegexIntentClassifier`
- `RegexCommandExtractors`

These are legacy/test helpers only. They are not registered in production chat capture and must not be used as an AI-unavailable fallback.

AI unavailable behavior is evidence-only:

- raw input is saved
- assistant explains that AI interpretation is unavailable
- diagnostics report `fallbackUsed = false`
- no command proposal is created

## Mapper Boundary

`CanonicalProposalMapper` maps extracted structured fields to existing payloads. It does not scrape `narrative`, `notes`, `unmappedInformation`, or raw text to fill structured fields.

Allowed mapper behavior:

- map `distanceMi` when AI already returned it as structured JSON
- map `enteredDistance` plus `enteredDistanceUnit` when both are structured
- preserve narrative/unmapped text into notes/details

Disallowed mapper behavior:

- infer distance, HR, RPE, calories, water, sleep duration, meal type, or intent from narrative text
- regex-scrape preserved text
- silently discard meaningful fragments

## Deterministic Tools

Tools validate and commit. They should not perform semantic extraction from free text. Missing optional fields may use simple defaults, such as `general`, but should not be inferred from descriptive text.
