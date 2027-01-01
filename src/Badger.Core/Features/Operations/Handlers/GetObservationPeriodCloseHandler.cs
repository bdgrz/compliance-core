using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Contracts;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AuditPopulations.Queries;
using Badger.Features.Operations.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Operations.Handlers;

/// <summary>Resolves one unambiguous scoped historical close from native identity discovery and exact source-backed period lineage.</summary>
public sealed class GetObservationPeriodCloseHandler(IObservationPeriodCloseDirectoryReader directory,
    ObservationPeriodDirectoryReadConsistency consistency, TypeIIPeriodReader periods)
    : IRequestHandler<GetObservationPeriodClose, ObservationPeriodCloseView>
{
    public async ValueTask<Result<ObservationPeriodCloseView>> HandleAsync(IRequestContext<GetObservationPeriodClose> context, CancellationToken ct)
    {
        var request = context.Request;
        var fence = await consistency.CaptureAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<ObservationPeriodCloseView>.Failure(fence.Error!);
        var identities = await directory.FindAsync(request.TenantId, request.ProgramId, request.ObservationPeriodCloseId, ct).ConfigureAwait(false);
        if (identities.Any(row => row.TenantId != request.TenantId || row.ProgramId != request.ProgramId || row.CloseId != request.ObservationPeriodCloseId))
            return Conflict("The close directory contains another tenant, program or close identity.");
        if (identities.Count > 1)
            return Conflict("The close identity is ambiguous across periods in this program.");
        Result<ObservationPeriodCloseView> result;
        if (identities.Count == 0)
            result = Result<ObservationPeriodCloseView>.Failure(new RequestError(RequestErrorKind.NotFound, "The frozen close was not found in this program."));
        else
        {
            var identity = identities[0];
            var read = await periods.TryReadAsync(request.TenantId, request.ProgramId, identity.PeriodId, ct).ConfigureAwait(false);
            if (!read.IsSuccess)
                return Result<ObservationPeriodCloseView>.Failure(read.Error!);
            var state = read.Value.View;
            var snapshot = state?.CloseSnapshots.SingleOrDefault(close => close.CloseSnapshotId == identity.CloseId);
            var fact = read.Value.FactById(identity.Source.EventId) as ITypeIIPeriodStateFact;
            if (state is null || snapshot is null || fact is null)
                return Conflict("The exact native close source is not visible yet.", true);
            if (identity.Source.Stream != read.Value.Stream || fact.Header.ProgramId != request.ProgramId ||
                fact.Header.LatestCloseSnapshotId != identity.CloseId || fact.Header.LatestCloseVersion != identity.Version ||
                fact.Revision != identity.PeriodRevision || snapshot.Version != identity.Version ||
                ContentDigest.OfJson(snapshot) != identity.SnapshotSha256 ||
                read.Value.FactById(identity.Source.EventId)!.Metadata!.AggregateVersion != identity.Source.AggregateVersion)
                return Conflict("The close locator differs from its exact authoritative historical snapshot.");
            result = Result<ObservationPeriodCloseView>.Success(new ObservationPeriodCloseView(request.TenantId, request.ProgramId,
                identity.CloseId, state.PeriodId, state.ExaminationId, snapshot, state.CloseSnapshots));
        }
        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId, fence.Value, ct).ConfigureAwait(false);
        return confirmed.IsSuccess ? result : Result<ObservationPeriodCloseView>.Failure(confirmed.Error!);
    }
    static Result<ObservationPeriodCloseView> Conflict(string message, bool transient = false) =>
        Result<ObservationPeriodCloseView>.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
