using Cntryl.Portia;
using Badger.Features.Changes.Services;
using Badger.Features.Programs.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.Changes.Commands;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Changes.Handlers;

public sealed class AssessSignificantChangeHandler(SignificantChangeOperations operations)
    : IRequestHandler<AssessSignificantChange, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<AssessSignificantChange> context, CancellationToken ct)
    {
        var request = context.Request;
        var (member, display) = ClientServiceActor.Snapshot(context);
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ChangeId,
            request.CommandId, nameof(AssessSignificantChange), request.ExpectedRevision, ActorReference.ForMember(member, display),
            (snapshot, operation, token) => ValueTask.FromResult(SignificantChangeOperations.Outcome(snapshot.Rules.Assess(request.ExpectedRevision, request.Content, member, display, operation.AcceptedAt))), ct);
    }
}
