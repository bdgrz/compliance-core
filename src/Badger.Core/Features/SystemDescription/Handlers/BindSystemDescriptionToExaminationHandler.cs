using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SystemDescription.Models;
using Badger.Features.SystemDescription.Services;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.SystemDescription.Handlers;

public sealed class BindSystemDescriptionToExaminationHandler(SystemDescriptionOperations operations) : IRequestHandler<BindSystemDescriptionToExamination>
{
    public ValueTask<Result> HandleAsync(IRequestContext<BindSystemDescriptionToExamination> context, CancellationToken ct)
    {
        var request = context.Request;
        return operations.ExecuteAsync(context, request.TenantId, request.ProgramId, request.DescriptionId, request.CommandId,
            nameof(BindSystemDescriptionToExamination), request.ExpectedRevision, (snapshot, operation, token) =>
            {
                var version = snapshot.FindVersion(request.Version);
                var id = version?.Scope.Stage switch
                {
                    "type_i" => version.Scope.TypeIBaselineId ?? Uuid.Empty,
                    "type_ii" => version.Scope.CloseSnapshotId ?? Uuid.Empty,
                    _ => Uuid.Empty,
                };
                var member = Uuid.Parse(operation.Actor.Id, System.Globalization.CultureInfo.InvariantCulture);
                return ValueTask.FromResult(SystemDescriptionOperations.Outcome(snapshot.Rules.BindToExamination(request.Version,
                    request.ExaminationId, request.BindingPurpose, id, member, operation.Actor.Display, operation.AcceptedAt)));
            }, (rules, operation) => new SystemDescriptionBoundBody(request.TenantId, request.ProgramId, request.DescriptionId, rules.Revision,
                rules.Read().Bindings.First(item => item.Version == request.Version && item.Purpose == request.BindingPurpose), operation.AcceptedAt), ct);
    }
}
