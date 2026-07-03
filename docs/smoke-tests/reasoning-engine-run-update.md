# Reasoning Engine Run Update Smoke Test

Purpose: Verify the first Reasoning Engine v1 vertical slice for `run.update` with explicit target `last run`.

Prerequisites:
- Development or Personal stack is running.
- AI-assisted capture is enabled and configured.
- At least one non-deleted run exists.

Steps:
1. Open the Web app.
2. Send this chat message:

   `Update last run - 4.0 miles speed 4.5 mph except final 0.25 miles at 5.4 mph. HR around 140, final part 154. RPE 4.`

3. Verify a proposal card appears.
4. Verify the proposal card shows:
   - tool `update_entry`
   - source `reasoning_engine`
   - target `last run`
   - resolved run id
   - `distanceMi = 4.0`
   - `avgHr = 140`
   - `maxHr = 154`
   - `rpe = 4`
   - narrative: `Maintained 4.5 mph for most of the run, increasing to 5.4 mph during the final 0.25 miles.`
   - compact reasoning trace
5. Before confirming, open Recent and verify the run has not changed.
6. Return to Chat and confirm the proposal.
7. Open Recent and verify the latest run was updated.
8. Verify no older run was changed.

Missing-context check:
1. Use a database/environment with no active run logs.
2. Send the same message.
3. Verify no proposal is created.
4. Verify the app reports that no run could be found to update.

Notes:
- This smoke test covers only `run.update` with explicit target `last run`.
- It does not cover meals, breakfast references, general context resolution, coaching, memory, embeddings, or new domains.
