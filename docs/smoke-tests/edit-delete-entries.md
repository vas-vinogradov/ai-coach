# Edit/Delete Entries Smoke Test

Expected ports:
- API: `http://localhost:5000`
- Web: `http://localhost:5001`

## Start

```powershell
.\scripts\start-dev.ps1
```

## Verify direct API edit/delete

1. Open the Web app at `http://localhost:5001`.
2. Create and confirm a normal entry, such as `Weight 93.5 kg`, `Lunch 800 kcal chicken bowl`, or `Run 5 miles in 55 minutes`.
3. Open the Recent tab.
4. Select `Edit` on the entry.
5. Enter the corrected value.
6. Confirm the Recent entry updates after the request completes.
7. Select `Delete` on the entry.
8. Confirm the browser delete prompt.
9. Confirm the entry disappears from Recent.

Deleted entries are soft-deleted with `status = deleted` and `deleted_at_utc`; they are hidden from Recent but kept in the database for audit/provenance.

## Verify chat corrections

Use Chat and confirm the generated proposal after each command:

```text
Delete last meal
Delete today's weight
Actually lunch was 950 kcal
Actually run was 6.2 miles
```

Expected behavior:
- Delete commands create `delete_entry` proposals.
- Correction commands create `update_entry` proposals.
- Confirming a delete hides the target entry from Recent.
- Confirming an update changes the existing committed entry.
- Real unrelated entries remain visible and unchanged.

## Troubleshooting

- If build or test complains that .NET 9 is missing but .NET 10 is installed, run with roll-forward:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet test
```

- If edit/delete fails with missing columns, apply migrations:

```powershell
$env:DOTNET_ROLL_FORWARD = "Major"
dotnet ef database update --project src/Roadmap80Coach.Infrastructure --startup-project src/Roadmap80Coach.Api
```
