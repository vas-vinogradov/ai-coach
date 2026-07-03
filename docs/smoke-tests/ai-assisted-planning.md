# Smoke Test: AI-Assisted Planning

Run this only against Development.

## Setup

```powershell
$env:OPENAI_API_KEY = "..."
$env:Roadmap80__AI__Enabled = "true"
.\scripts\start-dev.ps1
```

Open the Web app at `http://localhost:5001`.

## Natural meal phrase

1. Send: `Had a chicken bowl for lunch, probably 700 calories.`
2. Verify a proposal card appears.
3. Verify the proposal source badge says `ai_assisted`.
4. Confirm.
5. Open Recent and verify the meal appears.

## Friction phrase

1. Send: `Editing meals takes too many taps.`
2. Verify a friction proposal appears.
3. Confirm.
4. Open Dev/Friction and verify the item appears.
5. Verify it does not appear in the Recent health timeline.

## Correction phrase

1. Create and confirm a meal entry.
2. Send: `Actually lunch was 950 kcal.`
3. Verify an edit proposal appears.
4. Confirm.
5. Open Recent and verify the meal calories are updated.

## Run note/update phrase

1. Create and confirm a run entry.
2. Send: `Update last run with notes - speed 4.5 miles all but last 0.25 miles where it was 5.4 mph. HR was around 140 last part ~154. RPE 4.`
3. Verify the proposal card title says `Update last run`.
4. Verify the proposal source badge says `ai_assisted` or the reasoning-engine source for the run-update slice.
5. Confirm.
6. Verify the last run has notes, average HR around `140`, max HR around `154`, and RPE `4`.

## Cleanup

If the smoke data was created with non-real origin, use the Development cleanup endpoint:

```powershell
Invoke-RestMethod `
  -Method Post `
  -Uri http://localhost:5000/api/dev/cleanup/non-real-data `
  -ContentType application/json `
  -Body '{ "confirmText": "delete non-real data" }'
```

Disabling AI is useful for testing evidence-only behavior. With AI disabled, chat messages should not create proposals:

```powershell
Remove-Item Env:\Roadmap80__AI__Enabled -ErrorAction SilentlyContinue
```
