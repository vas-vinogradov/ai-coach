using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Reasoning;

public interface ILastRunContextResolver
{
    Task<ResolvedRunContext> ResolveLastRunAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class LastRunContextResolver : ILastRunContextResolver
{
    private readonly CoachDbContext _db;

    public LastRunContextResolver(CoachDbContext db)
    {
        _db = db;
    }

    public async Task<ResolvedRunContext> ResolveLastRunAsync(Guid userId, CancellationToken cancellationToken)
    {
        var latestRuns = await _db.RunLogs
            .AsNoTracking()
            .Where(x => x.UserId == userId && x.Status != "deleted")
            .OrderByDescending(x => x.StartedAtUtc ?? x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(2)
            .Select(x => new
            {
                x.Id,
                OccurredAtUtc = x.StartedAtUtc ?? x.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        if (latestRuns.Count == 0)
        {
            return new ResolvedRunContext("last run", null, null, "missing", 0m, Array.Empty<Guid>());
        }

        if (latestRuns.Count > 1 && latestRuns[0].OccurredAtUtc == latestRuns[1].OccurredAtUtc)
        {
            return new ResolvedRunContext(
                "last run",
                null,
                latestRuns[0].OccurredAtUtc,
                "ambiguous",
                0.5m,
                latestRuns.Select(x => x.Id).ToArray());
        }

        return new ResolvedRunContext(
            "last run",
            latestRuns[0].Id,
            latestRuns[0].OccurredAtUtc,
            "resolved",
            1m,
            new[] { latestRuns[0].Id });
    }
}
