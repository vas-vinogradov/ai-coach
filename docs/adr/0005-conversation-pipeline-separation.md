# ADR 0005: Separate Intent Classification from Command Extraction

## Status
Accepted

## Context
The previous conversation pipeline used a single extractor abstraction for multiple responsibilities:
- classify user intent
- extract structured command data
- implicitly determine command/tool shape

This coupling made extension riskier as additional slices (run logging and beyond) were added.

## Decision
Introduce explicit conversation pipeline components:
1. IIntentClassifier
2. IntentRouter
3. ICommandExtractor

The resulting write path is:
Conversation -> Classifier -> IntentResult -> Router -> CommandExtractor -> Proposal -> Validation -> Confirmation -> Commit

Domain tools remain deterministic commit handlers and do not perform intent extraction.

## Consequences
- Clear separation of concerns in the conversation layer.
- Easier extension for new intent families and commands.
- Deterministic commit boundary remains unchanged.
- Existing Slice 1 behavior is preserved while enabling future slices.
