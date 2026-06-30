# Minimal Chat UI Smoke Test

Date: 2026-06-29

Scope: Slice 3A minimal Blazor chat UI for existing backend flows.

Out of scope:
- AI/OpenAI calls
- OCR
- vision
- memory
- weekly summary
- dashboards
- bundles
- new domain logging types

## Environment

- PostgreSQL: Docker Compose service `postgres` running
- API base URL: `http://localhost:5016`
- Web base URL: `http://localhost:5017`
- Web API configuration: `CoachApi__BaseUrl=http://localhost:5016`

## Smoke Steps

1. Start PostgreSQL.
2. Apply EF Core migrations.
3. Start API on `http://localhost:5016`.
4. Start Web on `http://localhost:5017` with `CoachApi__BaseUrl=http://localhost:5016`.
5. Open the Web app.
6. Verify the home page renders a mobile-friendly chat UI.
7. Send `Log weight 97.1 kg this morning.` from chat.
8. Verify assistant response appears.
9. Verify a `log_weight` proposal card appears.
10. Confirm the proposal.
11. Verify weight commit succeeds.
12. Send `Log run 5 miles in 55 minutes` from chat.
13. Verify assistant response appears.
14. Verify a `log_run` proposal card appears.
15. Confirm the proposal.
16. Verify text-run commit succeeds.
17. Upload one PNG image under Image Evidence.
18. Verify raw input and attachment metadata appear.
19. Fill manual run values.
20. Create a manual/stub run proposal.
21. Verify a `log_run` proposal card appears.
22. Confirm the proposal.
23. Verify image/manual-stub run commit succeeds.

## Verification Evidence

Status: Pass.

Automated checks:
- `dotnet build`: passed with 0 warnings and 0 errors.
- `dotnet test`: passed, 11 tests.

Browser smoke evidence:
- Viewport: `390x844`.
- Page title: `Roadmap80 Coach`.
- Weight chat flow: `Log weight 97.1 kg this morning` produced a `log_weight` proposal and confirm dismissed the proposal card.
- Text run chat flow: `Log run 5 miles in 55 minutes` produced a `log_run` proposal and confirm dismissed the proposal card.
- Image evidence flow: uploaded `slice-3a-smoke.png`, displayed raw input and attachment metadata, created a manual/stub `log_run` proposal, and confirm dismissed the proposal card.
- Final active proposal card count: `0`.

Committed image/manual-stub proposal payload included:
- `source`: `image_evidence`
- `inferredFrom`: `manual_stub`
- `confidence`: `null`

## Final Outcome

Pass. Slice 3A UI smoke completed against the existing backend API flows.
