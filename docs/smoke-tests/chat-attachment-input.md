# Chat Attachment Input Smoke Test

Scope: Uploading image evidence from the main chat input.

Out of scope:
- AI vision
- OCR
- memory
- dashboards
- new domain types

## Environment

- API base URL: `http://localhost:5000`
- Web base URL: `http://localhost:5001`

## Smoke Steps

1. Start the local development environment.
2. Open `http://localhost:5001`.
3. Send a text-only message such as `Log weight 96.1 kg`.
4. Verify the existing chat proposal flow still works.
5. Use the attachment control beside the chat input to select one or more JPEG, PNG, or WebP images.
6. Optionally type a short note in the chat input.
7. Send the message.
8. Verify an image evidence card appears in the chat area.
9. Enter manual run values on the evidence card.
10. Select `Create Proposal`.
11. Verify a normal pending run proposal card appears.
12. Confirm the proposal.
13. Verify the proposal commits through the existing confirm flow.

## Expected Results

- Text-only messages use the existing `/api/chat/messages` flow.
- Messages with images use `/api/raw-inputs/image-run-evidence`.
- Manual run proposals use `/api/raw-inputs/{rawInputId}/run-proposals/manual-stub`.
- Confirm/reject behavior remains the existing pending proposal flow.
