using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SystemDescription.Services;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
namespace Badger.Features.SystemDescription.Handlers;

public sealed class ApproveSystemDescriptionHandler(SystemDescriptionOperations operations) : IRequestHandler<ApproveSystemDescription>
{
    public ValueTask<Result> HandleAsync(IRequestContext<ApproveSystemDescription> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!SystemDescriptionCommandActor.TryGet(context.Actor, request.TenantId, out var member, out var display))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Unauthorized, "A description decision requires a Bdgrz member identity.")));
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.DescriptionId, request.CommandId,
            nameof(ApproveSystemDescription), request.ExpectedRevision, (snapshot, operation, token) =>
            {
                var qualification = SystemDescriptionApprovalQualification.Check(snapshot);
                if (!qualification.IsSuccess)
                    return ValueTask.FromResult(qualification);
                return ValueTask.FromResult(SystemDescriptionOperations.Outcome(snapshot.Rules.Approve(request.Version, member, display, request.Rationale, operation.AcceptedAt)));
            }, (rules, operation) => null, ct);
    }
}
