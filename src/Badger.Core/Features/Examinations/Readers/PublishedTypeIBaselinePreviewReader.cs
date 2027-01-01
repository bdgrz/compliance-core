using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Artifacts.Contracts;
using Badger.Features.Artifacts.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.Snapshots.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Readers;

/// <summary>Publishes every complete canonical source body before a production baseline can freeze its references.</summary>
public sealed class PublishedTypeIBaselinePreviewReader(TypeIBaselinePreviewReader sources,
    IArtifactContentStore artifacts, IImmutableContentStore content) : ITypeIBaselinePreviewReader
{
    public ValueTask<Result<TypeIBaselinePreview>> ReadAsync(ExaminationEngagementView engagement,
        CancellationToken ct = default) => ReadAsync(engagement, Uuid.Empty, ct);

    public ValueTask<Result<TypeIBaselinePreview>> ReadAsync(ExaminationEngagementView engagement,
        Uuid requesterUserId, CancellationToken ct = default) => ReadCoreAsync(engagement, requesterUserId, null, ct);

    /// <summary>Publishes effective closing sources with the separately frozen receipt cutoff.</summary>
    public ValueTask<Result<TypeIBaselinePreview>> ReadClosingAsync(ExaminationEngagementView engagement,
        Uuid requesterUserId, DateTimeOffset recordedThrough, CancellationToken ct = default) =>
        ReadCoreAsync(engagement, requesterUserId, recordedThrough, ct);

    async ValueTask<Result<TypeIBaselinePreview>> ReadCoreAsync(ExaminationEngagementView engagement,
        Uuid requesterUserId, DateTimeOffset? recordedThrough, CancellationToken ct)
    {
        if (engagement is null)
            return Result<TypeIBaselinePreview>.Failure(new RequestError(RequestErrorKind.Validation,
                "A baseline source publication requires an engagement."));
        try
        {
            using var capture = SnapshotSourceCapture.Begin(engagement.TenantId);
            var read = await sources.ReadAsync(engagement, requesterUserId, recordedThrough, ct).ConfigureAwait(false);
            if (!read.IsSuccess)
                return read;
            var published = new List<TypeIBaselineSourceReference>(read.Value.Sources.Count);
            foreach (var source in read.Value.Sources)
            {
                if (!capture.TryGet(source.ContentSha256, out var material) || material is null)
                    return Failure("A complete canonical source body was not captured for " + source.Kind + ".", false);
                if (material.Blob.Bytes > ArtifactContentLimits.MaxContentLength)
                    return Failure("The complete source exceeds the artifact storage size limit.", false);
                await using var bytes = new FileStream(material.Path, FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, FileOptions.Asynchronous);
                var stored = await artifacts.StoreIfAbsentAsync(engagement.TenantId, bytes, ct).ConfigureAwait(false);
                if (stored.Content.TenantId != engagement.TenantId || stored.Content.Sha256 != material.Blob.Sha256 ||
                    stored.Content.Length != material.Blob.Bytes)
                    return Failure("A published source differs from its exact captured bytes.", false);
                await using var verified = await artifacts.OpenVerifiedAsync(stored.Content, ct).ConfigureAwait(false);
                if (verified is null)
                    return Failure("A complete canonical source is unavailable in verified tenant storage.", true);
                published.Add(source with { Content = material.Blob });
            }
            var entries = published.OrderBy(source => source.Kind, StringComparer.Ordinal)
                .ThenBy(source => source.RecordId.ToString(), StringComparer.Ordinal)
                .ThenBy(source => source.VersionId.ToString(), StringComparer.Ordinal)
                .Select(source => new SnapshotSourcePublicationEntry(source.Kind, source.RecordId, source.VersionId,
                    source.Revision, source.ContentSha256, source.Content!)).ToArray();
            var manifest = await content.WriteJsonAsync(engagement.TenantId.ToString(), Uuid.CreateVersion4(),
                SnapshotSourcePublicationManifest.Schema, new SnapshotSourcePublicationManifest(engagement.TenantId,
                    engagement.ProgramId, engagement.ExaminationEngagementId, entries)
                { RecordedThrough = recordedThrough, SourceCoverage = recordedThrough is null ? null : read.Value.SourceCoverage }, ct).ConfigureAwait(false);
            return Result<TypeIBaselinePreview>.Success(TypeIBaselinePreview.Create(read.Value.TenantId,
                read.Value.ProgramId, read.Value.ExaminationEngagementId, published, read.Value.Blockers,
                read.Value.ScopeDifferences, read.Value.SourceCoverage) with
            { SourceContentManifest = manifest });
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Failure("The canonical source publication cannot be verified.",
                exception is ImmutableContentUnavailableException);
        }
    }

    static Result<TypeIBaselinePreview> Failure(string message, bool transient) =>
        Result<TypeIBaselinePreview>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
