using Roadmap80Coach.Domain.Entities;
using Roadmap80Coach.Infrastructure.Persistence;

namespace Roadmap80Coach.Api.Tools;

internal static class OriginResolver
{
    public static string ForProposal(CommandProposal proposal, CoachDbContext db)
    {
        if (proposal.RawInputId is null)
        {
            return DataOrigins.RealUser;
        }

        var origin = db.RawInputs
            .Where(x => x.Id == proposal.RawInputId)
            .Select(x => x.Origin)
            .FirstOrDefault();

        return DataOrigins.Normalize(origin);
    }
}
