using Cntryl.Portia;
using Badger.Features.Changes.Services;
using Badger.Features.Programs.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.Changes.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Changes.Readers;
namespace Badger.Features.Changes.Handlers;

/// <summary>
///     Accepts an impact assessment once every follow-up work item it names belongs to the program. The check is made here,
///     where the assessor can correct it, so linking the accepted work afterwards cannot be refused.
/// </summary>
public sealed class AssessSignificantChangeHandler(SignificantChangeOperations operations,
    IChangeImpactWorkOwnershipReader ownership)
    : IRequestHandler<AssessSignificantChange, UnitResult>
{
    public ValueTask<Result<UnitResult>> HandleAsync(IRequestContext<AssessSignificantChange> context, CancellationToken ct)
    {
        var request = context.Request;
        var (member, display) = ClientServiceActor.Snapshot(context);
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.ChangeId,
            request.CommandId, nameof(AssessSignificantChange), request.ExpectedRevision, ActorReference.ForMember(member, display),
            async (snapshot, operation, token) =>
            {
                var assessed = SignificantChangeOperations.Outcome(snapshot.Rules.Assess(request.ExpectedRevision,
                    request.Content, member, display, operation.AcceptedAt));
                if (!assessed.IsSuccess || snapshot.Rules.Current?.CurrentAssessment is not { } assessment)
                    return assessed;
                Uuid[] work = [.. assessment.RelatedReviewWorkIds, .. assessment.RelatedCorrectiveActionIds];
                return work.Length == 0
                    ? assessed
                    : await ownership.ConfirmOwnedByProgramAsync(request.TenantId, request.ProgramId, work, token)
                        .ConfigureAwait(false);
            }, ct);
    }
}
