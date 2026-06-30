# Chat History Smoke Test

Date: 2026-06-29

Scope: Persistent chat history for the Chat tab.

Out of scope:
- editing
- deleting
- streaming
- memory
- analytics
- multi-user features

## Environment

- API base URL: `http://localhost:5016`
- Web base URL: `http://localhost:5017`
- Web API configuration: `CoachApi__BaseUrl=http://localhost:5016`

## Smoke Steps

1. Start API on `http://localhost:5016`.
2. Start Web on `http://localhost:5017` with `CoachApi__BaseUrl=http://localhost:5016`.
3. Open the Web app.
4. Send `Log weight 96.1`.
5. Verify the user message appears.
6. Verify the assistant response appears.
7. Reload the Web app.
8. Verify the previous user message still appears in Chat.
9. Verify the previous assistant response still appears in Chat.
10. Verify a new message can still create a proposal card.

## Verification Evidence

Status: Pass.

Checks:
- `dotnet build`: passed with 0 warnings and 0 errors.
- `dotnet test`: passed, 22 tests.
- UI reload smoke: passed.

UI evidence:
- Sent `Log weight 96.1 history ...`.
- Verified the user message appeared.
- Verified the assistant response `I parsed a weight log. Confirm to commit it.` appeared.
- Reloaded the app.
- Verified the same user message still appeared in Chat.
- Verified the same assistant response still appeared in Chat.

Note:
- Assistant messages are persisted for new exchanges after this change. Older conversations from before this slice may only contain user messages because assistant replies were not previously stored.
