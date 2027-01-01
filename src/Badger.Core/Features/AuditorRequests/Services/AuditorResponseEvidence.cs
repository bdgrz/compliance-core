using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Projections;
using Badger.Features.Evidence.Rules;
using Badger.Features.Evidence.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AuditorRequests.Services;

sealed class AuditorResponseEvidence(EvidenceArtifactDownloadAccess access,
    EvidenceArtifactMetadataRead metadata, TimeProvider clock)
{
    public async ValueTask<Result> RequireAvailableAsync(IRequestContext context, Uuid tenantId,
        IReadOnlyList<Uuid>? artifactIds, CancellationToken ct)
    {
        if (artifactIds is null || artifactIds.Count > 64 ||
            artifactIds.Any(static id => id == Uuid.Empty) ||
            artifactIds.Distinct().Count() != artifactIds.Count)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "Response evidence must use unique, nonempty artifact identities."));

        var captured = new List<EvidenceArtifactMetadataSnapshot>(artifactIds.Count);
        foreach (var artifactId in artifactIds)
        {
            var allowed = await access.RequireAsync(context, tenantId, artifactId, ct)
                .ConfigureAwait(false);
            if (!allowed.IsSuccess)
                return allowed;
            var result = await metadata.GetCapturedAsync(tenantId, artifactId, ct)
                .ConfigureAwait(false);
            if (!result.IsSuccess)
                return Result.Failure(result.Error);
            if (result.Value.Metadata.State != EvidenceArtifactStates.Available ||
                result.Value.AvailabilityRecordedAt is not { } availableAt ||
                availableAt > clock.GetUtcNow())
                return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                    "Response evidence must be clean and available before it can be included."));
            captured.Add(result.Value);
        }

        foreach (var item in captured)
        {
            var allowed = await access.RequireAsync(context, tenantId,
                item.Metadata.ArtifactId, ct).ConfigureAwait(false);
            if (!allowed.IsSuccess)
                return allowed;
            var unchanged = await metadata.CheckAsync(item.Metadata, ct).ConfigureAwait(false);
            if (!unchanged.IsSuccess)
                return unchanged;
        }
        return Result.Success;
    }
}
