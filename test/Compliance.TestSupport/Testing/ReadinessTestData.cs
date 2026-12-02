using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.Readiness.Models;
using Cntryl.Portia;

namespace Bdgrz.Compliance.Tests.Testing;

static class ReadinessTestData
{
    public static ReadinessBoundaryInput Boundary(Uuid tenantId, Uuid programId,
        IReadOnlyList<string> categories, DateTimeOffset asOf)
    {
        var boundaryId = Uuid.CreateVersion4();
        var versionId = Uuid.CreateVersion4();
        var actor = Uuid.CreateVersion4();
        return new ReadinessBoundaryInput(boundaryId,
        [
            new BoundaryVersionView(tenantId, boundaryId, programId, versionId, 1,
                new BoundaryContent("Service boundary", "readiness", categories, []), "approved",
                DateOnly.FromDateTime(asOf.AddDays(-1).UtcDateTime), actor, "Author", asOf.AddDays(-2)),
        ],
        [
            new BoundaryDecisionView(tenantId, boundaryId, Uuid.CreateVersion4(), versionId, 1,
                "approve", actor, "Approver", "Approved", asOf.AddDays(-1), null, null, null),
        ]);
    }
}
