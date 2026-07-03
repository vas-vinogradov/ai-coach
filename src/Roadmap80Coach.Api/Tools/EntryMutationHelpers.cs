using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Domain.Commands;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

internal static class EntryMutationHelpers
{
    public static string NormalizeEntryType(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();
        return normalized is "breakfast" or "lunch" or "dinner" or "snack" ? "meal" : normalized;
    }

    public static async Task<bool> SoftDeleteAsync(CoachDbContext db, Guid userId, string entryType, Guid? entryId, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        switch (NormalizeEntryType(entryType))
        {
            case "weight":
                var weight = await PickWeight(db, userId, entryId, cancellationToken);
                if (weight is null) return false;
                weight.Status = "deleted";
                weight.DeletedAtUtc = now;
                return true;
            case "run":
                var run = await PickRun(db, userId, entryId, cancellationToken);
                if (run is null) return false;
                run.Status = "deleted";
                run.DeletedAtUtc = now;
                return true;
            case "meal":
                var meal = await PickMeal(db, userId, entryId, cancellationToken);
                if (meal is null) return false;
                meal.Status = "deleted";
                meal.DeletedAtUtc = now;
                return true;
            default:
                var capture = await PickCapture(db, userId, entryType, entryId, cancellationToken);
                if (capture is null) return false;
                capture.Status = "deleted";
                capture.DeletedAtUtc = now;
                return true;
        }
    }

    public static async Task<bool> UpdateAsync(CoachDbContext db, Guid userId, UpdateEntryPayload payload, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        switch (NormalizeEntryType(payload.EntryType))
        {
            case "weight":
                var weight = await PickWeight(db, userId, payload.EntryId, cancellationToken);
                if (weight is null || payload.WeightKg is null) return false;
                weight.WeightKg = payload.WeightKg.Value;
                weight.EnteredValue = payload.WeightKg.Value;
                weight.EnteredUnit = "kg";
                weight.UpdatedAtUtc = now;
                return true;
            case "run":
                var run = await PickRun(db, userId, payload.EntryId, cancellationToken);
                if (run is null) return false;
                var runChanged = false;
                if (payload.DistanceMi is not null)
                {
                    if (payload.DistanceMi is <= 0m or > 200m) return false;
                    run.EnteredDistance = payload.DistanceMi.Value;
                    run.EnteredDistanceUnit = "mi";
                    run.DistanceM = (int)decimal.Round(payload.DistanceMi.Value * 1609.344m, MidpointRounding.AwayFromZero);
                    runChanged = true;
                }

                if (payload.AvgHr is not null)
                {
                    if (!IsValidHeartRate(payload.AvgHr.Value)) return false;
                    run.AvgHr = payload.AvgHr;
                    runChanged = true;
                }

                if (payload.MaxHr is not null)
                {
                    if (!IsValidHeartRate(payload.MaxHr.Value)) return false;
                    run.MaxHr = payload.MaxHr;
                    runChanged = true;
                }

                if (payload.Rpe is not null)
                {
                    if (payload.Rpe is < 1 or > 10) return false;
                    run.Rpe = payload.Rpe;
                    runChanged = true;
                }

                var runNotes = FirstNonBlank(payload.Notes, payload.Details);
                if (!string.IsNullOrWhiteSpace(runNotes))
                {
                    run.Notes = AppendNote(run.Notes, runNotes);
                    runChanged = true;
                }

                if (!runChanged) return false;
                run.UpdatedAtUtc = now;
                return true;
            case "meal":
                var meal = await PickMeal(db, userId, payload.EntryId, cancellationToken);
                if (meal is null) return false;
                if (!string.IsNullOrWhiteSpace(payload.Details)) meal.Description = payload.Details.Trim();
                if (payload.CaloriesKcal is not null) meal.CaloriesKcal = payload.CaloriesKcal;
                meal.UpdatedAtUtc = now;
                return true;
            default:
                var capture = await PickCapture(db, userId, payload.EntryType, payload.EntryId, cancellationToken);
                if (capture is null) return false;
                if (!string.IsNullOrWhiteSpace(payload.Details)) capture.Details = payload.Details.Trim();
                if (payload.Amount is not null) capture.Amount = payload.Amount;
                if (!string.IsNullOrWhiteSpace(payload.Unit)) capture.Unit = payload.Unit.Trim();
                capture.UpdatedAtUtc = now;
                return true;
        }
    }

    private static Task<WeightLog?> PickWeight(CoachDbContext db, Guid userId, Guid? id, CancellationToken ct)
    {
        var query = db.WeightLogs.Where(x => x.UserId == userId && x.Status != "deleted");
        return id is null
            ? query.OrderByDescending(x => x.MeasuredAtUtc).FirstOrDefaultAsync(ct)
            : query.SingleOrDefaultAsync(x => x.Id == id, ct);
    }

    private static Task<RunLog?> PickRun(CoachDbContext db, Guid userId, Guid? id, CancellationToken ct)
    {
        var query = db.RunLogs.Where(x => x.UserId == userId && x.Status != "deleted");
        return id is null
            ? query.OrderByDescending(x => x.StartedAtUtc ?? x.CreatedAtUtc).FirstOrDefaultAsync(ct)
            : query.SingleOrDefaultAsync(x => x.Id == id, ct);
    }

    private static Task<MealLog?> PickMeal(CoachDbContext db, Guid userId, Guid? id, CancellationToken ct)
    {
        var query = db.MealLogs.Where(x => x.UserId == userId && x.Status != "deleted");
        return id is null
            ? query.OrderByDescending(x => x.MealAtUtc).FirstOrDefaultAsync(ct)
            : query.SingleOrDefaultAsync(x => x.Id == id, ct);
    }

    private static Task<CaptureLog?> PickCapture(CoachDbContext db, Guid userId, string entryType, Guid? id, CancellationToken ct)
    {
        var normalized = NormalizeEntryType(entryType);
        var query = db.CaptureLogs.Where(x => x.UserId == userId && x.EntryType == normalized && x.Status != "deleted");
        return id is null
            ? query.OrderByDescending(x => x.OccurredAtUtc).FirstOrDefaultAsync(ct)
            : query.SingleOrDefaultAsync(x => x.Id == id, ct);
    }

    private static bool IsValidHeartRate(int value)
    {
        return value is >= 30 and <= 240;
    }

    private static string? FirstNonBlank(params string?[] values)
    {
        return values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim();
    }

    private static string AppendNote(string? current, string addition)
    {
        var trimmed = addition.Trim();
        return string.IsNullOrWhiteSpace(current)
            ? trimmed
            : $"{current.Trim()}\n{trimmed}";
    }
}
