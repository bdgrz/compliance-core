using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.Snapshots.Commands;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Handlers;

public sealed class RegenerateProgramScopeSnapshotManifestHandler(IAggregateReader reader)
    : IRequestHandler<RegenerateProgramScopeSnapshotManifest,
        ProgramScopeSnapshotManifestRegeneration>
{
    public async ValueTask<Result<ProgramScopeSnapshotManifestRegeneration>> HandleAsync(
        IRequestContext<RegenerateProgramScopeSnapshotManifest> context, CancellationToken ct)
    {
        var request = context.Request;
        var source = await reader.HydrateAsync(new ImmutableSnapshot(request.TenantId,
            request.SnapshotId), ct).ConfigureAwait(false);
        if (!source.IsFrozen || source.Id != request.SnapshotId)
            return Failure(RequestErrorKind.NotFound, "The snapshot was not found.");

        var lineage = await SnapshotAmendmentLineage.InspectAsync(reader, source,
            request.TenantId, SnapshotAmendmentLineage.MaximumAmendmentLinks,
            ct).ConfigureAwait(false);
        if (lineage.ExceedsMaximum)
            return Failure(RequestErrorKind.Conflict,
                "The snapshot amendment lineage exceeds the supported depth.");
        if (!lineage.IsConsistent)
            return Failure(RequestErrorKind.Conflict,
                "The snapshot source manifest is inconsistent.");

        var (canonicalManifest, contentSha256) = SnapshotContentIdentity.Manifest(source.Manifest!);
        return Result<ProgramScopeSnapshotManifestRegeneration>.Success(
            new ProgramScopeSnapshotManifestRegeneration(request.TenantId, request.SnapshotId,
                canonicalManifest, contentSha256));
    }

    static Result<ProgramScopeSnapshotManifestRegeneration> Failure(RequestErrorKind kind,
        string message) => Result<ProgramScopeSnapshotManifestRegeneration>.Failure(
            new RequestError(kind, message));
}
