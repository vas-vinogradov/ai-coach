using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Entries;

public sealed class RecentEntriesService
{
    private readonly CoachDbContext _db;

    public RecentEntriesService(CoachDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<RecentEntryResponse>> GetRecentAsync(int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 200);

        var weights = await _db.WeightLogs
            .AsNoTracking()
            .Select(x => new
            {
                x.Id,
                EntryType = "weight",
                OccurredAt = x.MeasuredAtUtc,
                x.Source,
                x.EnteredValue,
                x.EnteredUnit,
                x.WeightKg
            })
            .ToListAsync(cancellationToken);

        var runs = await _db.RunLogs
            .AsNoTracking()
            .Select(x => new
            {
                x.Id,
                EntryType = "run",
                OccurredAt = x.StartedAtUtc ?? x.CreatedAtUtc,
                x.Source,
                x.DistanceM,
                x.DurationS,
                x.Rpe
            })
            .ToListAsync(cancellationToken);

        var meals = await _db.MealLogs
            .AsNoTracking()
            .Select(x => new
            {
                x.Id,
                EntryType = "meal",
                OccurredAt = x.MealAtUtc,
                x.Source,
                x.MealType,
                x.Description,
                x.CaloriesKcal,
                x.ProteinG
            })
            .ToListAsync(cancellationToken);

        return weights
            .Select(x => new RecentEntryResponse(
                x.Id,
                x.EntryType,
                x.OccurredAt,
                $"Weight {FormatDecimal(x.EnteredValue)} {x.EnteredUnit}",
                x.EnteredUnit == "kg" ? $"{FormatDecimal(x.WeightKg)} kg" : $"{FormatDecimal(x.WeightKg)} kg from {FormatDecimal(x.EnteredValue)} {x.EnteredUnit}",
                x.Source))
            .Concat(runs.Select(x => new RecentEntryResponse(
                x.Id,
                x.EntryType,
                x.OccurredAt,
                $"Run {FormatDistance(x.DistanceM)}",
                BuildRunSubtitle(x.DurationS, x.Rpe),
                x.Source)))
            .Concat(meals.Select(x => new RecentEntryResponse(
                x.Id,
                x.EntryType,
                x.OccurredAt,
                Capitalize(x.MealType),
                BuildMealSubtitle(x.Description, x.CaloriesKcal, x.ProteinG),
                x.Source)))
            .OrderByDescending(x => x.OccurredAt)
            .ThenBy(x => x.EntryType, StringComparer.Ordinal)
            .Take(normalizedLimit)
            .ToArray();
    }

    private static string BuildRunSubtitle(int durationS, int? rpe)
    {
        var subtitle = FormatDuration(durationS);
        return rpe is null ? subtitle : $"{subtitle} - RPE {rpe}";
    }

    private static string BuildMealSubtitle(string description, int? caloriesKcal, decimal? proteinG)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(description))
        {
            parts.Add(description);
        }

        if (caloriesKcal is not null)
        {
            parts.Add($"{caloriesKcal} kcal");
        }

        if (proteinG is not null)
        {
            parts.Add($"{FormatDecimal(proteinG.Value)}g protein");
        }

        return string.Join(" - ", parts);
    }

    private static string FormatDistance(int meters)
    {
        var miles = meters / 1609.344m;
        return $"{FormatDecimal(decimal.Round(miles, 2, MidpointRounding.AwayFromZero))} mi";
    }

    private static string FormatDuration(int seconds)
    {
        var duration = TimeSpan.FromSeconds(seconds);
        return duration.TotalHours >= 1
            ? $"{(int)duration.TotalHours}:{duration.Minutes:00}:{duration.Seconds:00}"
            : $"{duration.Minutes}:{duration.Seconds:00}";
    }

    private static string FormatDecimal(decimal value)
    {
        return value.ToString("0.##");
    }

    private static string Capitalize(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? "Meal"
            : string.Concat(value[..1].ToUpperInvariant(), value.AsSpan(1));
    }
}
