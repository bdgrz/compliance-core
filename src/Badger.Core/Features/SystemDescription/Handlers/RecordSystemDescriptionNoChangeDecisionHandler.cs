using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Services;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
namespace Badger.Features.SystemDescription.Handlers;

public sealed class RecordSystemDescriptionNoChangeDecisionHandler(SystemDescriptionOperations operations) : IRequestHandler<RecordSystemDescriptionNoChangeDecision>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordSystemDescriptionNoChangeDecision> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!SystemDescriptionCommandActor.TryGet(context.Actor, request.TenantId, out var member, out var display))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Unauthorized, "A description decision requires a Bdgrz member identity.")));
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.DescriptionId, request.CommandId,
            nameof(RecordSystemDescriptionNoChangeDecision), request.ExpectedRevision, (snapshot, operation, token) =>
            {
                return ValueTask.FromResult(SystemDescriptionOperations.Outcome(snapshot.Rules.RecordNoChangeDecision(request.Version, request.ChangeId, request.Rationale, member, display, operation.AcceptedAt)));
            }, (rules, operation) => new SystemDescriptionNoChangeRecordedBody(request.TenantId, request.ProgramId, request.DescriptionId, rules.Revision, rules.NoChangeDecisions.First(item => item.Version == request.Version && item.ChangeId == request.ChangeId), operation.AcceptedAt), ct);
    }
}
