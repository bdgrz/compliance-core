using Cntryl.Portia;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Commitments.Projections;

public sealed class CommitmentResponsibilityReadSnapshot(Uuid tenantId, ResponsibilityScope scope,
    IReadOnlyList<ResponsibilityAssignmentView> assignments)
{
    public Uuid TenantId { get; } = tenantId;
    public ResponsibilityScope Scope { get; } = scope;
    public IReadOnlyList<ResponsibilityAssignmentView> ReadAssignments() => assignments;
}
