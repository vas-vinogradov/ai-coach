# Pending Proposals Smoke Test

Scope: Persistent display of uncommitted command proposals.

Out of scope:
- editing proposal payloads
- analytics
- memory
- streaming
- dashboards or summaries

## Environment

- API base URL: `http://localhost:5000`
- Web base URL: `http://localhost:5001`
- PostgreSQL: local Docker Compose

## Smoke Steps

1. Start the local development environment.
2. Open `http://localhost:5001`.
3. Send `Log weight 96.1 kg`.
4. Verify a `Weight log` proposal card appears.
5. Reload the Web app.
6. Verify the pending proposal card still appears.
7. Confirm the proposal.
8. Verify the card is removed from pending proposals.
9. Reload the Web app.
10. Verify the confirmed proposal no longer appears.
11. Send another proposal, such as `Log run 5 miles in 55 minutes`.
12. Reload the Web app.
13. Verify the pending proposal card still appears.
14. Reject the proposal.
15. Reload the Web app.
16. Verify the rejected proposal no longer appears.

## Expected Results

- `GET /api/command-proposals/pending?limit=20` returns only proposals with `Proposed` status.
- Committed proposals do not reappear as confirmable cards.
- Rejected proposals do not reappear as confirmable cards.
- Acting on a stale already-decided proposal produces a clear non-success response, and the UI refreshes pending proposals.
