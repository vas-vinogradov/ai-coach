# Checkpoint After Slice 2B

Date: 2026-06-28

## 1. Implemented Capabilities

- Weight logging from chat.
- Text-based run logging from chat.
- Image/evidence-based run logging with manual/stub extraction.
- Raw input spine for incoming chat text and image evidence.
- Attachment metadata for image evidence.
- Local dev attachment storage under `storage/raw-input-attachments/...`.
- Command proposals linked to raw inputs.
- Explicit confirmation before domain writes.
- Deterministic domain tool commits for weight and run logs.
- Row-level run provenance:
  - `source`
  - `inferred_from`
  - `confidence`

## 2. Proven Architecture Seams

- Conversation planning is separate from command extraction.
- Rule-based extraction remains behind the planner seam.
- `ChatWorkflowService` coordinates persistence and confirmation flow.
- Domain tools validate and commit commands deterministically.
- Proposal creation does not write domain log rows.
- Raw inputs preserve source evidence before proposals are created.
- Proposals can trace back to raw inputs through `raw_input_id`.
- Image evidence can create raw input and attachment metadata without automatic extraction.
- Manual/stub proposals can use existing run-log confirmation and validation paths.

## 3. Deferred Capabilities

- OCR.
- Vision AI.
- OpenAI extraction.
- Multi-command bundles.
- Field-level provenance.
- Image preview/retrieval UI.
- Attachment delete/replace flows.
- Cloud/object storage.
- Dashboards.
- Weekly summary.
- Memory features.
- Coaching responses.
- Mobile/PWA interaction polish.

## 4. Known Risks

- The backend flows are usable mostly through API/smoke tests, not through a real user interface.
- iPhone/PWA capture flow is unproven, especially for image evidence upload.
- Manual/stub run proposal creation is API-first and not ergonomic yet.
- Regex extraction is intentionally narrow.
- Attachment storage is local-dev only.
- There is no user-facing review screen for proposal payloads before confirmation.
- There is no authenticated image serving or preview path.
- One message/input still creates at most one proposal.

## 5. Next Slice Options

- Slice 3A: minimal chat UI for existing backend flows.
- Slice 3B: proposal review and confirmation UI.
- Slice 3C: image evidence upload UI.
- Slice 3D: basic run/weight history view.
- Slice 4A: OCR or vision extraction spike.
- Slice 4B: multi-command planning and bundle design.

## 6. Recommended Next Slice

Recommended next slice:

Slice 3A — minimal chat UI for existing backend flows.

Reason:

The backend now proves weight logging, text run logging, and image-evidence/manual-stub run logging. The next risk is usability, especially from iPhone/PWA.

Slice 3A should keep scope narrow:
- Use existing backend endpoints.
- Let the user send chat text.
- Show the proposed command.
- Let the user confirm the proposal.
- Avoid dashboards, summaries, AI, bundles, and new domain behavior.
