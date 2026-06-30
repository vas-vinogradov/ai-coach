# Meal Log Chat Smoke Test

Date: 2026-06-29

Scope: Slice 4A meal logging from chat.

Out of scope:
- memory
- weekly summary
- dashboards
- AI vision
- Strava
- Apple Health
- bundles

## Environment

- API base URL: `http://localhost:5016`
- Web base URL: `http://localhost:5017`
- Web API configuration: `CoachApi__BaseUrl=http://localhost:5016`
- Database migration: `20260629043000_AddMealLogs`

## Smoke Steps

1. Apply EF Core migrations.
2. Start API on `http://localhost:5016`.
3. Start Web on `http://localhost:5017` with `CoachApi__BaseUrl=http://localhost:5016`.
4. Open the Web app at an iPhone-sized viewport.
5. Send `Lunch 850 kcal chicken rice`.
6. Verify assistant response appears.
7. Verify a `log_meal` proposal card appears with `Meal log`.
8. Verify the payload includes `caloriesKcal`.
9. Confirm the proposal.
10. Verify the proposal card is dismissed and `log_meal committed.` appears.
11. Send `Log weight 97.1 kg this morning`.
12. Confirm the `log_weight` proposal.
13. Send `Log run 5 miles in 55 minutes`.
14. Confirm the `log_run` proposal.

## Verification Evidence

Status: Pass.

Automated checks:
- `dotnet build`: passed with 0 warnings and 0 errors.
- `dotnet test`: passed, 15 tests.
- `dotnet-ef database update`: applied `20260629043000_AddMealLogs`.

Browser smoke evidence:
- Viewport: `390x844`.
- Page title: `Roadmap80 Coach`.
- Meal chat flow: `Lunch 850 kcal chicken rice` produced a `log_meal` proposal and confirm dismissed the proposal card.
- Weight regression flow: `Log weight 97.1 kg this morning` produced and confirmed a `log_weight` proposal.
- Run regression flow: `Log run 5 miles in 55 minutes` produced and confirmed a `log_run` proposal.
- Final active proposal card count: `0`.

## Final Outcome

Pass. Slice 4A meal logging works through the chat-first proposal-confirm UI without changing the existing weight, run, or image-evidence flows.
