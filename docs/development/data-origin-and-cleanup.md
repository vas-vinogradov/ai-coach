# Data Origin and Cleanup

Roadmap80 stores an `origin` on raw inputs and committed entries so real daily logs can be separated from smoke, seed, and Codex-created test data.

## Origins

- `real_user`
- `smoke_test`
- `dev_seed`
- `codex_test`

The app UI defaults to `real_user`.

Smoke or development callers can send an explicit origin:

```json
{
  "userId": "11111111-1111-1111-1111-111111111111",
  "message": "Log weight 90.1 kg",
  "origin": "smoke_test"
}
```

For multipart image evidence uploads, send an `origin` form field:

```text
origin=smoke_test
```

## Timeline Badges

Recent / Today's Timeline hides the origin for `real_user` entries.

Entries with another origin show a small badge such as:

```text
smoke_test
```

## Cleanup

Use the guarded cleanup endpoint to delete non-real data while keeping `real_user` data.

Endpoint:

```http
POST /api/dev/cleanup/non-real-data
```

Body:

```json
{
  "confirmText": "delete non-real data"
}
```

PowerShell example:

```powershell
$body = @{ confirmText = "delete non-real data" } | ConvertTo-Json
Invoke-RestMethod `
  -Method Post `
  -Uri http://localhost:5000/api/dev/cleanup/non-real-data `
  -ContentType "application/json" `
  -Body $body
```

The endpoint deletes:

- non-real `weight_logs`
- non-real `run_logs`
- non-real `meal_logs`
- non-real `capture_logs`
- non-real `raw_inputs`
- attachments linked to non-real raw inputs
- command proposals linked to non-real raw inputs

It does not delete `real_user` rows.

## Verification Smoke

1. Create a smoke entry with `origin = smoke_test`.
2. Confirm the proposal.
3. Open Recent / Today's Timeline.
4. Verify a `smoke_test` badge appears.
5. Create or keep a `real_user` entry.
6. Call the cleanup endpoint with confirmation text.
7. Verify the smoke entry is removed.
8. Verify the real entry remains.
