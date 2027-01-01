using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Evidence.Handlers;

public sealed class RecordEvidenceArtifactInspectionHandler(IAggregateExecutor executor)
    : IRequestHandler<RecordEvidenceArtifactInspection>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordEvidenceArtifactInspection> context,
        CancellationToken ct)
    {
        if (!RequestActor.IsSystem(context.Actor))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Artifact inspection results can only be recorded by a trusted system process.")));

        var request = context.Request;
        return executor.ExecuteAsync(new EvidenceArtifact(request.TenantId, request.ArtifactId), artifact =>
            CommandFailureRequestAdapter.ToOutcome(artifact.RecordInspection(request.Outcome,
                request.InspectedAt)), context, ct);
    }
}
