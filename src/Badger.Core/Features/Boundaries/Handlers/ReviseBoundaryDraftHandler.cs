using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Boundaries.Commands;
namespace Badger.Features.Boundaries.Handlers;

public sealed class ReviseBoundaryDraftHandler(BoundaryOperations operations, IBoundaryReferenceValidator references)
    : IRequestHandler<ReviseBoundaryDraft>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ReviseBoundaryDraft> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteUnitAsync(context, request.TenantId, null, request.BoundaryId, request.CommandId,
            nameof(ReviseBoundaryDraft), request.ExpectedRevision,
            (snapshot, actor, at, token) => references.ValidateAsync(request.TenantId, snapshot.ProgramId, request.Content, token),
            (rules, actor, at) => BoundaryOperations.Outcome(rules.Revise(request.DraftVersionId, request.ExpectedRevision,
                request.Content, actor.MemberId, actor.Display, at)), null, null, ct);
    }
}
