using Cntryl.Portia;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Boundaries.Projections;

public sealed class BoundaryResponsibilityReadSnapshot(Uuid tenantId, ResponsibilityScope scope,
    IReadOnlyList<ResponsibilityAssignmentView> assignments)
{
    public Uuid TenantId { get; } = tenantId;
    public ResponsibilityScope Scope { get; } = scope;
    public IReadOnlyList<ResponsibilityAssignmentView> ReadAssignments() => assignments;
}
