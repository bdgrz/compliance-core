using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Retention.Projections;
using Badger.Features.Retention.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
namespace Badger.Features.Retention.Readers;

static class ArtifactRetentionSourceReader
{
    public static async ValueTask<Result<ArtifactRetentionSourceSnapshot>> LoadAsync(IAggregateReader reader,
        Uuid tenantId, string kind, Uuid id, CancellationToken ct)
    {
        if (tenantId == Uuid.Empty || id == Uuid.Empty || !ArtifactRetentionRules.IsSupportedSource(kind))
            return Result<ArtifactRetentionSourceSnapshot>.Failure(new RequestError(RequestErrorKind.Validation,
                "Retention requires a supported tenant source."));
        ArtifactRetentionSourceSnapshot? snapshot = null;
        if (kind == "evidence_artifact")
        {
            var artifact = await reader.HydrateAsync(new EvidenceArtifact(tenantId, id), ct).ConfigureAwait(false);
            if (artifact.IsCreated && artifact.Registration is { } registration && registration.TenantId == tenantId &&
                registration.ArtifactId == id && artifact.Content is { } content && artifact.ContentSha256 is { } sha)
                snapshot = new(new(tenantId, kind, id, sha.ToLowerInvariant()), artifact.CommittedStreamPosition,
                    content.PeriodStart, content.PeriodEnd);
        }
        else
        {
            var batch = await reader.HydrateAsync(new ApplicationImportBatch(tenantId, id), ct).ConfigureAwait(false);
            // Retention binds the immutable staged observation, so its position is that of the staging fact: later
            // lifecycle facts of the batch never change what is retained.
            if (batch.IsCreated && batch.Staged is { Metadata: { } stagedMetadata } staged && staged.TenantId == tenantId &&
                staged.BatchId == id && batch.ContentDigest is { } sha)
                snapshot = new(new(tenantId, kind, id, sha.ToLowerInvariant()), stagedMetadata.AggregateVersion);
        }
        return snapshot is not null
            ? Result<ArtifactRetentionSourceSnapshot>.Success(snapshot)
            : Result<ArtifactRetentionSourceSnapshot>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The retained source was not found."));
    }

    public static async ValueTask<Result> CheckAsync(IAggregateReader reader,
        ArtifactRetentionSourceSnapshot original, CancellationToken ct)
    {
        var current = await LoadAsync(reader, original.Source.TenantId, original.Source.SourceKind,
            original.Source.SourceId, ct).ConfigureAwait(false);
        return current.IsSuccess && current.Value == original ? Result.Success : Result.Failure(
            new RequestError(RequestErrorKind.Conflict, "The retained source changed during this request.", isTransient: true));
    }
}
