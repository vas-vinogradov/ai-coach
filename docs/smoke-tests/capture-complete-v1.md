# Capture Complete v1 Smoke Test

Scope: Daily capture domains and correction primitives.

Out of scope:
- OCR
- AI vision
- coaching
- analytics
- external integrations

## Environment

- API base URL: `http://localhost:5000`
- Web base URL: `http://localhost:5001`

## Smoke Steps

1. Start the local development environment.
2. Send `Slept 7.5 hours`.
3. Confirm the proposal.
4. Send `Water 24 oz`.
5. Confirm the proposal.
6. Send `Symptom: mild headache`.
7. Confirm the proposal.
8. Send `Note: capture complete smoke`.
9. Confirm the proposal.
10. Send `Took magnesium`.
11. Confirm the proposal.
12. Send `Actually sleep was 8 hours`.
13. Confirm the update proposal.
14. Send `Delete last note`.
15. Confirm the delete proposal.
16. Open Recent / Today's Timeline.
17. Verify sleep, water, symptom, and supplement entries appear.
18. Verify the deleted note no longer appears.

## Expected Results

- All supported capture domains use proposal/confirmation.
- Confirmed capture entries appear in Today's Timeline.
- Update/delete operations are deterministic proposals.
- Existing weight, meal, and run flows still work.
