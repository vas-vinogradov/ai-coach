using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Application.Entries;
using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;
using Xunit;

namespace Roadmap80Coach.Api.Tests;

public sealed class RecentEntriesTests
{
    [Fact]
    public async Task Recent_Entries_Are_Returned_In_OccurredAt_Descending_Order()
    {
        await using var db = BuildDbContext();
        var service = new RecentEntriesService(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");

        db.WeightLogs.Add(new WeightLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MeasuredAtUtc = baseTime.AddMinutes(-30),
            EnteredValue = 96.1m,
            EnteredUnit = "kg",
            WeightKg = 96.1m,
            Source = "chat",
            CreatedAtUtc = baseTime.AddMinutes(-30)
        });

        db.RunLogs.Add(new RunLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            DistanceM = 8047,
            DurationS = 3300,
            EnteredDistance = 5m,
            EnteredDistanceUnit = "mi",
            EnteredDuration = "in 55 minutes",
            StartedAtUtc = baseTime.AddMinutes(-10),
            Source = "chat",
            InferredFrom = "rule_based_text",
            Confidence = 0.90m,
            CreatedAtUtc = baseTime.AddMinutes(-10)
        });

        db.MealLogs.Add(new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MealAtUtc = baseTime.AddMinutes(-20),
            MealType = "lunch",
            Description = "chicken rice",
            CaloriesKcal = 850,
            Source = "chat",
            InferredFrom = "rule_based_text",
            Confidence = 0.85m,
            CreatedAtUtc = baseTime.AddMinutes(-20)
        });

        await db.SaveChangesAsync();

        var entries = await service.GetRecentAsync(50, CancellationToken.None);

        Assert.Collection(
            entries,
            first => Assert.Equal("run", first.EntryType),
            second => Assert.Equal("meal", second.EntryType),
            third => Assert.Equal("weight", third.EntryType));
    }

    [Fact]
    public async Task Recent_Entries_Respect_Limit()
    {
        await using var db = BuildDbContext();
        var service = new RecentEntriesService(db);
        var userId = Guid.NewGuid();
        var baseTime = DateTimeOffset.Parse("2026-06-29T12:00:00Z");

        db.WeightLogs.Add(new WeightLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MeasuredAtUtc = baseTime.AddMinutes(-1),
            EnteredValue = 96.1m,
            EnteredUnit = "kg",
            WeightKg = 96.1m,
            Source = "chat",
            CreatedAtUtc = baseTime.AddMinutes(-1)
        });

        db.MealLogs.Add(new MealLog
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            MealAtUtc = baseTime.AddMinutes(-2),
            MealType = "dinner",
            Description = "salmon",
            Source = "chat",
            InferredFrom = "rule_based_text",
            Confidence = 0.85m,
            CreatedAtUtc = baseTime.AddMinutes(-2)
        });

        await db.SaveChangesAsync();

        var entries = await service.GetRecentAsync(1, CancellationToken.None);

        var entry = Assert.Single(entries);
        Assert.Equal("weight", entry.EntryType);
    }

    private static CoachDbContext BuildDbContext()
    {
        var options = new DbContextOptionsBuilder<CoachDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        return new CoachDbContext(options);
    }
}
