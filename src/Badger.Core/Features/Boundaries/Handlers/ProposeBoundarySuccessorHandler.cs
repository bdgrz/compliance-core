using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Boundaries.Commands;
using Badger.Features.Boundaries.Models;
namespace Badger.Features.Boundaries.Handlers;

public sealed class ProposeBoundarySuccessorHandler(BoundaryOperations operations, IBoundaryReferenceValidator references)
    : IRequestHandler<ProposeBoundarySuccessor, BoundaryRegistration>
{
    public ValueTask<Result<BoundaryRegistration>> HandleAsync(IRequestContext<ProposeBoundarySuccessor> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync<ProposeBoundarySuccessor, BoundaryRegistration>(context, request.TenantId, null,
            request.BoundaryId, request.CommandId, nameof(ProposeBoundarySuccessor), request.ExpectedRevision,
            async (snapshot, actor, at, token) => snapshot.Revision != request.ExpectedRevision
                ? Result.Failure(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("boundary", snapshot.Revision)).ToRequestError())
                : await references.ValidateAsync(request.TenantId, snapshot.ProgramId, request.Content, token).ConfigureAwait(false),
            (rules, actor, at) => BoundaryOperations.Outcome(rules.ProposeSuccessor(request.ExpectedApprovedVersionId ?? Uuid.Empty,
                Uuid.CreateVersion5(request.CommandId, "draft"), request.Content, actor.MemberId, actor.Display, at, request.CommandId)), null, null, ct);
    }
}
