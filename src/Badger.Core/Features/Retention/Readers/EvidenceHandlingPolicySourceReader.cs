using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Retention.Readers;

static class EvidenceHandlingPolicySourceReader
{
    public static async ValueTask<Result<EvidenceHandlingPolicySourceSnapshot>> LoadAsync(
        IAggregateReader reader, Uuid tenantId, Uuid artifactId, CancellationToken ct)
    {
        var artifact = await reader.HydrateAsync(new EvidenceArtifact(tenantId, artifactId), ct)
            .ConfigureAwait(false);
        if (!artifact.IsCreated || artifact.Content is null || artifact.ContentSha256 is null ||
            artifact.ContentLength is null || artifact.State is null)
            return Result<EvidenceHandlingPolicySourceSnapshot>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The evidence artifact was not found in this tenant."));
        var source = new ArtifactRetentionSource(tenantId, "evidence_artifact", artifactId,
            artifact.ContentSha256.ToLowerInvariant());
        return Result<EvidenceHandlingPolicySourceSnapshot>.Success(new(source,
            artifact.CommittedStreamPosition, artifact.ContentLength.Value, artifact.State,
            artifact.Content.HandlingClass));
    }

    public static async ValueTask<Result> CheckAsync(IAggregateReader reader,
        EvidenceHandlingPolicySourceSnapshot original, CancellationToken ct)
    {
        var current = await LoadAsync(reader, original.Source.TenantId,
            original.Source.SourceId, ct).ConfigureAwait(false);
        return current.IsSuccess && current.Value == original
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evidence artifact changed during the handling-policy decision.", isTransient: true));
    }
}
