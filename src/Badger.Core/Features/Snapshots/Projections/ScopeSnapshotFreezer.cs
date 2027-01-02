using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Boundaries.Services;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Authorizers;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Snapshots.Projections;

public sealed class ScopeSnapshotFreezer(IProgramDirectoryReader programs,
    IBoundaryDirectoryReader boundaries, IAggregateReader reader, BoundaryReader boundarySources,
    IAggregateExecutor executor, TimeProvider clock)
{
    public async ValueTask<Result<SnapshotRegistration>> FreezeAsync<TRequest>(
        IRequestContext<TRequest> context, Uuid tenantId, Uuid programId,
        long expectedProgramRevision, Uuid boundaryId, Uuid approvedBoundaryVersionId,
        Uuid? amendsSnapshotId, string? amendmentReason, CancellationToken ct)
        where TRequest : IRequestBase
    {
        try
        {
            if (programId == Uuid.Empty || boundaryId == Uuid.Empty ||
                approvedBoundaryVersionId == Uuid.Empty || expectedProgramRevision < 1 ||
                (amendsSnapshotId is null) != (amendmentReason is null) ||
                (amendmentReason is not null &&
                 (string.IsNullOrWhiteSpace(amendmentReason) || amendmentReason.Length > 4000)))
                return Failure(RequestErrorKind.Validation,
                    "A scope snapshot requires exact source versions and valid amendment details.");

            var snapshotId = context.RequestId;
            var recorded = await reader.HydrateAsync(new ImmutableSnapshot(tenantId, snapshotId), ct)
                .ConfigureAwait(false);
            if (recorded.IsFrozen)
                return recorded.Repeat(programId, expectedProgramRevision, boundaryId, approvedBoundaryVersionId,
                    amendsSnapshotId, amendmentReason, RbacIds.Member(tenantId, RequireUser(context)));

            var program = await reader.HydrateAsync(new ComplianceProgram(tenantId, programId), ct)
                .ConfigureAwait(false);
            if (!program.IsCreated)
                return Failure(RequestErrorKind.NotFound, "The program was not found.");
            if (program.Revision < expectedProgramRevision)
                return Failure(RequestErrorKind.Conflict,
                    "The program source has not reached the requested revision.");
            var programRevision = await programs.GetRevisionAsync(tenantId, programId,
                expectedProgramRevision, ct).ConfigureAwait(false);
            if (programRevision is null)
                return Failure(RequestErrorKind.Conflict,
                    "The program revision projection has not reached the requested revision.");
            if (programRevision.ProgramId != programId ||
                programRevision.Revision != expectedProgramRevision)
                return Failure(RequestErrorKind.Conflict,
                    "The program revision projection returned inconsistent content.");

            var boundary = await boundarySources.ReadAsync(tenantId, boundaryId, ct).ConfigureAwait(false);
            if (!boundary.IsCreated || !boundary.IsVisible || boundary.ProgramId != programId)
                return Failure(RequestErrorKind.NotFound, "The boundary was not found.");
            var approved = await boundaries.GetVersionAsync(tenantId, boundaryId,
                approvedBoundaryVersionId, ct).ConfigureAwait(false);
            if (approved is null)
                return boundary.IsVersionApproved(approvedBoundaryVersionId)
                    ? Failure(RequestErrorKind.Conflict,
                        "The approved boundary version projection has not caught up.")
                    : Failure(RequestErrorKind.NotFound,
                        "The approved boundary version was not found.");
            if (approved.Status != "approved" &&
                boundary.IsVersionApproved(approvedBoundaryVersionId))
                return Failure(RequestErrorKind.Conflict,
                    "The approved boundary version projection has not caught up.");
            if (approved.Status != "approved" || approved.TenantId != tenantId ||
                approved.BoundaryId != boundaryId || approved.ProgramId != programId)
                return Failure(RequestErrorKind.NotFound,
                    "The approved boundary version was not found.");

            var rootSnapshotId = snapshotId;
            if (amendsSnapshotId is { } priorId)
            {
                if (priorId == snapshotId)
                    return Failure(RequestErrorKind.Validation,
                        "An amendment cannot name itself as its predecessor.");
                var prior = await reader.HydrateAsync(new ImmutableSnapshot(tenantId, priorId), ct)
                    .ConfigureAwait(false);
                if (!prior.IsFrozen)
                    return Failure(RequestErrorKind.NotFound, "The prior snapshot was not found.");
                if (prior.ProgramId != programId)
                    return Failure(RequestErrorKind.NotFound, "The prior snapshot was not found.");
                var lineage = await SnapshotAmendmentLineage.InspectAsync(reader, prior, tenantId,
                    SnapshotAmendmentLineage.MaximumAmendmentLinks - 1, ct).ConfigureAwait(false);
                if (!lineage.IsConsistent || lineage.ExceedsMaximum)
                    return Failure(RequestErrorKind.Conflict,
                        "The prior snapshot lineage is invalid or has reached the supported amendment limit.");
                rootSnapshotId = prior.RootSnapshotId;
            }

            var manifest = new ProgramScopeManifest(1, tenantId, programId,
                expectedProgramRevision, SnapshotContentIdentity.ProgramRevision(programRevision),
                boundaryId, approvedBoundaryVersionId,
                SnapshotContentIdentity.ApprovedBoundaryVersion(approved));
            var (canonicalJson, digest) = SnapshotContentIdentity.Manifest(manifest);
            var userId = RequireUser(context);
            return await executor.ExecuteAsync(new ImmutableSnapshot(tenantId, snapshotId),
                snapshot => AggregateOutcome.CommitOnSuccess(snapshot.Freeze(rootSnapshotId,
                    amendsSnapshotId, programId, manifest, canonicalJson, digest,
                    amendmentReason, RbacIds.Member(tenantId, userId),
                    UserIdentityClaims.BdgrzDisplay(context.Actor, userId),
                    clock.GetUtcNow())), context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<SnapshotRegistration>.Failure(BoundaryReadFailure.Of(failure));
        }
    }

    static Uuid RequireUser<TRequest>(IRequestContext<TRequest> context) where TRequest : IRequestBase =>
        UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("ProgramManagementAuthorizer must reject this actor.");

    static Result<SnapshotRegistration> Failure(RequestErrorKind kind, string message) =>
        Result<SnapshotRegistration>.Failure(new RequestError(kind, message));
}
