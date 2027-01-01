using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Commands;
namespace Badger.Features.AccessControl.Handlers;

public sealed class CleanupRetiredMembershipRelationshipHandler(MemberAuthorityCleanup cleanup)
    : IRequestHandler<CleanupRetiredMembershipRelationship>
{
    public ValueTask<Result> HandleAsync(IRequestContext<CleanupRetiredMembershipRelationship> context,
        CancellationToken ct) => cleanup.ReconcileAsync(context, ct);
}
