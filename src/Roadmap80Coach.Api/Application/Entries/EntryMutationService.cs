using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Entries;

public sealed class EntryMutationService
{
    private readonly CoachDbContext _db;

    public EntryMutationService(CoachDbContext db)
    {
        _db = db;
    }

    public async Task<(bool Success, string Message)> UpdateAsync(
        string entryType,
        Guid id,
        UpdateEntryRequest request,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        switch (NormalizeEntryType(entryType))
        {
            case "weight":
                var weight = await _db.WeightLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (weight is null) return (false, "Weight entry not found.");
                if (request.WeightKg is null or < 20m or > 400m) return (false, "WeightKg is required and must be plausible.");
                weight.WeightKg = request.WeightKg.Value;
                weight.EnteredValue = request.WeightKg.Value;
                weight.EnteredUnit = "kg";
                weight.UpdatedAtUtc = now;
                break;
            case "run":
                var run = await _db.RunLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (run is null) return (false, "Run entry not found.");
                var runChanged = false;
                if (request.DistanceMi is not null)
                {
                    if (request.DistanceMi is <= 0m or > 200m) return (false, "DistanceMi must be plausible.");
                    run.EnteredDistance = request.DistanceMi.Value;
                    run.EnteredDistanceUnit = "mi";
                    run.DistanceM = (int)decimal.Round(request.DistanceMi.Value * 1609.344m, MidpointRounding.AwayFromZero);
                    runChanged = true;
                }

                if (request.AvgHr is not null)
                {
                    if (!IsValidHeartRate(request.AvgHr.Value)) return (false, "AvgHr must be plausible.");
                    run.AvgHr = request.AvgHr;
                    runChanged = true;
                }

                if (request.MaxHr is not null)
                {
                    if (!IsValidHeartRate(request.MaxHr.Value)) return (false, "MaxHr must be plausible.");
                    run.MaxHr = request.MaxHr;
                    runChanged = true;
                }

                if (request.Rpe is not null)
                {
                    if (request.Rpe is < 1 or > 10) return (false, "Rpe must be between 1 and 10.");
                    run.Rpe = request.Rpe;
                    runChanged = true;
                }

                var runNotes = FirstNonBlank(request.Notes, request.Details);
                if (!string.IsNullOrWhiteSpace(runNotes))
                {
                    run.Notes = AppendNote(run.Notes, runNotes);
                    runChanged = true;
                }

                if (!runChanged) return (false, "At least one run field is required.");
                run.UpdatedAtUtc = now;
                break;
            case "meal":
                var meal = await _db.MealLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (meal is null) return (false, "Meal entry not found.");
                if (request.CaloriesKcal is < 0 or > 10000) return (false, "CaloriesKcal must be plausible.");
                if (!string.IsNullOrWhiteSpace(request.Details)) meal.Description = request.Details.Trim();
                if (request.CaloriesKcal is not null) meal.CaloriesKcal = request.CaloriesKcal;
                meal.UpdatedAtUtc = now;
                break;
            default:
                var capture = await _db.CaptureLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (capture is null) return (false, "Capture entry not found.");
                if (!string.IsNullOrWhiteSpace(request.Details)) capture.Details = request.Details.Trim();
                if (request.Amount is not null) capture.Amount = request.Amount;
                if (!string.IsNullOrWhiteSpace(request.Unit)) capture.Unit = request.Unit.Trim();
                capture.UpdatedAtUtc = now;
                break;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (true, "Entry updated.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(string entryType, Guid id, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        switch (NormalizeEntryType(entryType))
        {
            case "weight":
                var weight = await _db.WeightLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (weight is null) return (false, "Weight entry not found.");
                weight.Status = "deleted";
                weight.DeletedAtUtc = now;
                break;
            case "run":
                var run = await _db.RunLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (run is null) return (false, "Run entry not found.");
                run.Status = "deleted";
                run.DeletedAtUtc = now;
                break;
            case "meal":
                var meal = await _db.MealLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (meal is null) return (false, "Meal entry not found.");
                meal.Status = "deleted";
                meal.DeletedAtUtc = now;
                break;
            default:
                var capture = await _db.CaptureLogs.SingleOrDefaultAsync(x => x.Id == id && x.Status != "deleted", cancellationToken);
                if (capture is null) return (false, "Capture entry not found.");
                capture.Status = "deleted";
                capture.DeletedAtUtc = now;
                break;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return (true, "Entry deleted.");
    }

    private static string NormalizeEntryType(string value)
    {
        var normalized = value.Trim().ToLowerInvariant();
        return normalized is "breakfast" or "lunch" or "dinner" or "snack" ? "meal" : normalized;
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
