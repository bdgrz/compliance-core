using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Commands;
namespace Badger.Features.Evidence.Authorizers;

sealed class EvidenceArtifactInspectionAuthorizer
    : IRequestAuthorizer<RecordEvidenceArtifactInspection>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<RecordEvidenceArtifactInspection> context,
        CancellationToken ct) => ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "Artifact inspection results can only be recorded by a trusted system process.")));
}
