using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Examinations.Models;
using Badger.Features.Examinations.Queries;
using Badger.Features.Examinations.Readers;
using Badger.Features.Snapshots.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.Examinations.Handlers;

public sealed class GetTypeIBaselineHandler(IExaminationEngagementDirectoryReader directory, IDomainEventReader events,
    ExaminationEngagementReader examinations, IImmutableContentStore? content = null)
    : IRequestHandler<GetTypeIBaseline, TypeIBaselineView>
{
    public async ValueTask<Result<TypeIBaselineView>> HandleAsync(
        IRequestContext<GetTypeIBaseline> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.TypeIBaselineId == Uuid.Empty)
            return Result<TypeIBaselineView>.Failure(new RequestError(
                RequestErrorKind.Validation, "Tenant, program, and baseline identities are required."));

        var before = await directory.LoadCheckpointAsync(request.TenantId, ct).ConfigureAwait(false);
        if (await HasPendingSourceAsync(request.TenantId, before, ct).ConfigureAwait(false))
            return BehindSource();
        var matches = await directory.FindBaselinesAsync(request.TenantId, request.ProgramId,
            request.TypeIBaselineId, ct).ConfigureAwait(false);
        if (matches.Count > 2 || matches.Any(row => row.TenantId != request.TenantId || row.ProgramId != request.ProgramId ||
            row.TypeIBaselineId != request.TypeIBaselineId || row.ExaminationEngagementId == Uuid.Empty) ||
            matches.Select(row => row.ExaminationEngagementId).Distinct().Count() != matches.Count)
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict, "The baseline locator returned invalid owner scope."));
        var after = await directory.LoadCheckpointAsync(request.TenantId, ct).ConfigureAwait(false);
        if (before != after || await HasPendingSourceAsync(request.TenantId, after, ct).ConfigureAwait(false))
            return BehindSource();
        if (matches.Count > 1)
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The baseline identity belongs to more than one examination in the requested program."));
        if (matches.Count == 0)
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The Type I baseline was not found."));
        TypeIBaselineView? view;
        try
        {
            var snapshot = await examinations.ReadAsync(request.TenantId, request.ProgramId,
                matches[0].ExaminationEngagementId, ct).ConfigureAwait(false);
            if (snapshot.Owner.Header is { } header && header.ProgramId != request.ProgramId)
                return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The baseline locator contradicts its exact native program binding."));
            view = snapshot.View is null ? null : snapshot.Rules.BaselineHistory.SingleOrDefault(
                item => item.TypeIBaselineId == request.TypeIBaselineId);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact baseline source cannot be verified: " + exception.Message,
                exception is ImmutableContentUnavailableException));
        }
        if (view is null)
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The located baseline has not reached its exact native source.", true));
        async ValueTask<Result<TypeIBaselineView>> CompleteAsync(TypeIBaselineView value)
        {
            var final = await directory.LoadCheckpointAsync(request.TenantId, ct).ConfigureAwait(false);
            return final != before || await HasPendingSourceAsync(request.TenantId, final, ct).ConfigureAwait(false)
                ? BehindSource() : Result<TypeIBaselineView>.Success(value);
        }
        if (view.SourceContentManifest is null)
            return await CompleteAsync(view).ConfigureAwait(false);
        if (content is null)
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The frozen source byte proof cannot be verified."));
        try
        {
            var publication = await SnapshotSourcePublicationReader.ReadAsync(content, request.TenantId,
                request.ProgramId, view.ExaminationEngagementId, view.SourceContentManifest, ct).ConfigureAwait(false);
            if (publication.Sources.Count != view.Sources.Count)
                throw new ImmutableContentIntegrityException("The baseline source publication is incomplete.");
            var enriched = new List<TypeIBaselineSourceReference>(view.Sources.Count);
            foreach (var source in view.Sources)
            {
                var physical = publication.Sources.SingleOrDefault(item => item.SourceType == source.Kind &&
                    item.RecordId == source.RecordId && item.VersionId == source.VersionId && item.Version == source.Revision &&
                    item.LogicalSha256 == source.ContentSha256)?.Content;
                if (physical is null)
                    throw new ImmutableContentIntegrityException("The baseline omits an exact physical source proof.");
                enriched.Add(source with { Content = physical });
            }
            return await CompleteAsync(view with { Sources = enriched }).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The source byte proof is unavailable: " + exception.Message, true));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The source byte proof does not verify: " + exception.Message, false));
        }
    }

    async ValueTask<bool> HasPendingSourceAsync(Uuid tenantId, ProjectionCheckpoint checkpoint, CancellationToken ct)
    {
        await using var pending = events.ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString(), "examinations"),
            checkpoint.Cursor, ct).GetAsyncEnumerator(ct);
        return await pending.MoveNextAsync().ConfigureAwait(false);
    }

    static Result<TypeIBaselineView> BehindSource() => Result<TypeIBaselineView>.Failure(new RequestError(RequestErrorKind.Conflict,
        "The examination baseline directory changed or has not reached its exact source. Retry the read.", true));
}
