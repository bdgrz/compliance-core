using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Services;

public sealed class WorkRelationshipReadConsistency(IWorkRelationshipDirectoryReader directory,
    IAggregateReader reader, IDomainEventReader events)
{
    public async ValueTask<Result<WorkRelationshipView>> GetAsync(Uuid tenantId, Uuid relationshipId,
        long? minimumRevision, CancellationToken ct)
    {
        if (minimumRevision is < 1)
            return Result<WorkRelationshipView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum work relationship revision must be positive."));
        var source = await reader.HydrateAsync(new WorkRelationship(tenantId, relationshipId), ct)
            .ConfigureAwait(false);
        if (!source.IsCreated)
            return Result<WorkRelationshipView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The work relationship was not found."));
        var view = await directory.GetAsync(tenantId, relationshipId, ct).ConfigureAwait(false);
        if (view is not null && view.TenantId == tenantId && view.RelationshipId == relationshipId &&
            view.Revision >= source.Revision &&
            (minimumRevision is null || view.Revision >= minimumRevision))
            return Result<WorkRelationshipView>.Success(view);
        return Result<WorkRelationshipView>.Failure(new RequestError(RequestErrorKind.Conflict,
            minimumRevision is { } minimum && source.Revision < minimum
                ? $"The work relationship source has not reached revision {minimum}."
                : "The work relationship projection has not reached the requested revision.",
            isTransient: true));
    }

    /// <summary>Checks the source area cursor before returning even an empty list.</summary>
    public async ValueTask<Result> EnsureListCaughtUpAsync(Uuid tenantId, CancellationToken ct)
    {
        var fence = await CaptureListFenceAsync(tenantId, ct).ConfigureAwait(false);
        return fence.IsSuccess ? Result.Success : Result.Failure(fence.Error);
    }

    /// <summary>
    ///     Returns the projection checkpoint once it has reached the source, so a multi-page read can
    ///     later prove with <see cref="EnsureFenceHeldAsync" /> that nothing was projected meanwhile.
    /// </summary>
    public async ValueTask<Result<ProjectionCheckpoint>> CaptureListFenceAsync(Uuid tenantId,
        CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(tenantId, ct)
            .ConfigureAwait(false);
        await using var pending = events.ReadAsync(
            EventStreamPattern.ForPattern(tenantId.ToString(), "work-relationships"),
            checkpoint.Cursor, ct).GetAsyncEnumerator(ct);
        return await pending.MoveNextAsync().ConfigureAwait(false)
            ? Result<ProjectionCheckpoint>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The work relationship list projection has not reached the source.", isTransient: true))
            : Result<ProjectionCheckpoint>.Success(checkpoint);
    }

    /// <summary>Fails transiently when the projection moved past a captured fence.</summary>
    public async ValueTask<Result> EnsureFenceHeldAsync(Uuid tenantId, ProjectionCheckpoint fence,
        CancellationToken ct)
    {
        var current = await directory.LoadCheckpointAsync(tenantId, ct).ConfigureAwait(false);
        return current.Cursor.Value == fence.Cursor.Value
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The roster changed while it was being read.", isTransient: true));
    }
}
