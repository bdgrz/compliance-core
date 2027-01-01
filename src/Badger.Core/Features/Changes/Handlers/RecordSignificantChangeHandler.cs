using Cntryl.Portia;
using Badger.Features.Changes.Services;
using Badger.Features.Programs.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.Changes.Commands;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Changes.Handlers;

public sealed class RecordSignificantChangeHandler(SignificantChangeOperations operations)
    : IRequestHandler<RecordSignificantChange, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<RecordSignificantChange> context, CancellationToken ct)
    {
        var request = context.Request;
        var (member, display) = ClientServiceActor.Snapshot(context);
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ChangeId,
            request.ChangeId, nameof(RecordSignificantChange), null, ActorReference.ForMember(member, display),
            (snapshot, operation, token) => ValueTask.FromResult(SignificantChangeOperations.Outcome(snapshot.Rules.Record(request.Content, member, display, operation.AcceptedAt))), ct);
    }
}
