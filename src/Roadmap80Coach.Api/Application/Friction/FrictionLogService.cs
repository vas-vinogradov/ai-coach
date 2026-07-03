using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Api.Contracts;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Application.Friction;

public sealed class FrictionLogService
{
    private readonly CoachDbContext _db;

    public FrictionLogService(CoachDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<FrictionLogResponse>> GetOpenAsync(int limit, CancellationToken cancellationToken)
    {
        var normalizedLimit = Math.Clamp(limit, 1, 200);

        return await _db.FrictionLogs
            .AsNoTracking()
            .Where(x => x.Status == "open")
            .OrderByDescending(x => x.CreatedAtUtc)
            .ThenByDescending(x => x.Id)
            .Take(normalizedLimit)
            .Select(x => new FrictionLogResponse(
                x.Id,
                x.Type,
                x.Title,
                x.Description,
                x.Area,
                x.Severity,
                x.Status,
                x.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }
}
