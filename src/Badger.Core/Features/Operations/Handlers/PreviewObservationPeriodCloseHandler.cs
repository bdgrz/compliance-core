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
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AuditPopulations.Queries;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Readers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Handlers;

/// <summary>Source-backed read-only close readiness; publishing immutable candidate bytes never admits or changes the period.</summary>
public sealed class PreviewObservationPeriodCloseHandler(IAggregateReader reader, TypeIIPeriodReader periods,
    ITypeIIPeriodCloseReconciliation sources, TimeProvider clock)
    : IRequestHandler<PreviewObservationPeriodClose, ObservationPeriodClosePreview>
{
    public async ValueTask<Result<ObservationPeriodClosePreview>> HandleAsync(IRequestContext<PreviewObservationPeriodClose> context, CancellationToken ct)
    {
        var request = context.Request;
        if (RequestActor.IsSystem(context.Actor) || !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user))
            return Result<ObservationPeriodClosePreview>.Failure(new RequestError(RequestErrorKind.Forbidden, "A close preview requires a current personal program reader."));
        var read = await periods.TryReadAsync(request.TenantId, request.ProgramId, request.ObservationPeriodId, ct).ConfigureAwait(false);
        if (!read.IsSuccess)
            return Result<ObservationPeriodClosePreview>.Failure(read.Error!);
        var period = read.Value;
        if (period.View is not { } state)
            return Result<ObservationPeriodClosePreview>.Failure(new RequestError(RequestErrorKind.NotFound, "The observation period has not opened in this program."));
        var at = clock.GetUtcNow();
        var operation = RootOperation.Provenance(Uuid.CreateVersion4(), nameof(PreviewObservationPeriodClose), period.Stream,
            ActorReference.ForMember(RbacIds.Member(request.TenantId, user), UserIdentityClaims.BdgrzDisplay(context.Actor, user)),
            period.Revision, AuthoredIntentDigest.Compute(request), at);
        try
        {
            var source = await sources.ReadAsync(period, context.Actor, user, operation, ct).ConfigureAwait(false);
            if (!source.IsSuccess)
                return Result<ObservationPeriodClosePreview>.Failure(source.Error!);
            var current = await reader.HydrateAsync(new TypeIIPeriod(request.TenantId, request.ProgramId, request.ObservationPeriodId), ct).ConfigureAwait(false);
            if (current.NativeSequence != period.Owner.NativeSequence || current.CommittedStreamPosition != period.Owner.CommittedStreamPosition)
                return Conflict("The period changed during its close preview. Retry the query.", true);
            var value = source.Value;
            if (value.RecordedThrough != at || !value.ExpectedOccurrenceIds.OrderBy(id => id.ToString(), StringComparer.Ordinal)
                    .SequenceEqual(state.ExpectedOccurrences.Select(item => item.OccurrenceId).OrderBy(id => id.ToString(), StringComparer.Ordinal)))
                return Conflict("The close preview source differs from its exact expected population or server receipt cut.");
            var blockers = value.SourceBlockers.ToList();
            if (period.PendingOperationId is not null)
                blockers.Add("An opening or amendment is still being applied.");
            if (DateOnly.FromDateTime(at.UtcDateTime) <= state.PeriodEnd)
                blockers.Add("The complete observation interval has not ended.");
            var ready = blockers.Count == 0 && value.MissingWorkIds.Count == 0 && value.DuplicateOccurrenceIds.Count == 0 &&
                value.ExpectedOccurrenceIds.OrderBy(id => id.ToString(), StringComparer.Ordinal)
                    .SequenceEqual(value.ActualOccurrenceIds.OrderBy(id => id.ToString(), StringComparer.Ordinal));
            return Result<ObservationPeriodClosePreview>.Success(new ObservationPeriodClosePreview(request.TenantId, request.ProgramId,
                request.ObservationPeriodId, period.Revision, ready, value.ExpectedOccurrenceIds.Count, value.ActualOccurrenceIds.Count,
                value.MissingWorkIds, value.DuplicateOccurrenceIds, value.UnresolvedMaterialItemIds, blockers, value.SourceDifferences, at));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Conflict("The exact close preview source content cannot be verified.", exception is ImmutableContentUnavailableException);
        }
    }
    static Result<ObservationPeriodClosePreview> Conflict(string message, bool transient = false) =>
        Result<ObservationPeriodClosePreview>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
