# Recent Today Grouping Smoke Test

Scope: Recent tab grouping and quick filters for committed entries.

Out of scope:
- editing entries
- dashboards
- weekly summaries
- new entry types

## Environment

- API base URL: `http://localhost:5000`
- Web base URL: `http://localhost:5001`

## Smoke Steps

1. Start the local development environment.
2. Create and confirm at least one entry today, such as `Log weight 96.1 kg`.
3. Open `http://localhost:5001`.
4. Select the Recent tab.
5. Verify a `Today` group appears.
6. Verify today's meal, weight, and run entries appear in newest-first order when present.
7. Select the `Today` filter.
8. Verify only today's entries are shown.
9. Select `Last 7 days`.
10. Verify entries from the last seven local calendar days are shown and grouped as `Today`, `Yesterday`, or `Earlier`.
11. Select `All`.
12. Verify older entries can appear under `Earlier`.

## Expected Results

- Recent remains read-only.
- Entries are grouped as `Today`, `Yesterday`, and `Earlier`.
- Entries are newest first within each group.
- Filters do not change stored data.
