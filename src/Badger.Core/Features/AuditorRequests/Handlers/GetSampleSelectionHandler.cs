using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Services;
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
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AuditorRequests.Queries;
using Badger.Features.AuditorRequests.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Handlers;

public sealed class GetSampleSelectionHandler(IAuditorRequestDirectoryReader directory,
    AuditorRequestDirectoryReadConsistency consistency, AuditorRequestReader requests)
    : IRequestHandler<GetSampleSelection, SampleSelectionView>
{
    public ValueTask<Result<SampleSelectionView>> HandleAsync(IRequestContext<GetSampleSelection> context,
        CancellationToken ct) => AuditorRequestRead.ClassifyAsync<SampleSelectionView>(async () =>
        {
            var request = context.Request;
            if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.SampleSelectionId == Uuid.Empty)
                return Fail(AuditorRequestRead.InvalidIdentity());
            var fence = await consistency.CaptureAsync(request.TenantId, ct).ConfigureAwait(false);
            if (!fence.IsSuccess)
                return Fail(fence.Error!);
            var matches = await directory.FindSelectionAsync(request.TenantId, request.ProgramId, request.SampleSelectionId, ct)
                .ConfigureAwait(false);
            if (matches.Count > 2 || matches.Any(row => row.TenantId != request.TenantId || row.ProgramId != request.ProgramId ||
                row.SampleSelectionId != request.SampleSelectionId || row.AuditorRequestId == Uuid.Empty) ||
                matches.Select(static row => row.AuditorRequestId).Distinct().Count() != matches.Count)
                return Fail(new RequestError(RequestErrorKind.Conflict, "The sample selection locator returned another or duplicate scope."));
            SampleSelectionView? view = null;
            if (matches.Count == 1)
            {
                view = await requests.ReadSelectionAsync(request.TenantId, request.ProgramId, matches[0].AuditorRequestId,
                    request.SampleSelectionId, ct).ConfigureAwait(false);
                if (view is not null && (view.TenantId != request.TenantId || view.ProgramId != request.ProgramId ||
                    view.AuditorRequestId != matches[0].AuditorRequestId || view.SampleSelectionId != request.SampleSelectionId))
                    return Fail(new RequestError(RequestErrorKind.Conflict, "The sample selection source has another exact owner."));
            }
            var confirmed = await consistency.ConfirmAsync(request.TenantId, fence.Value, ct).ConfigureAwait(false);
            if (!confirmed.IsSuccess)
                return Fail(confirmed.Error!);
            if (matches.Count > 1)
                return Fail(new RequestError(RequestErrorKind.Conflict,
                    "The selection identity belongs to more than one request in this program."));
            return matches.Count == 0
                ? Fail(new RequestError(RequestErrorKind.NotFound, "The sample selection was not found."))
                : view is not null ? Result<SampleSelectionView>.Success(view)
                : Fail(new RequestError(RequestErrorKind.Conflict, "The admitted sample selection is not materialized yet.", true));
        });

    static Result<SampleSelectionView> Fail(RequestError error) => Result<SampleSelectionView>.Failure(error);
}
