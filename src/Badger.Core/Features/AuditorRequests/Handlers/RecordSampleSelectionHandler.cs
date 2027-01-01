using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditorRequests.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.AuditorRequests.Handlers;

/// <summary>
///     Admits an auditor's selection of exact frozen population rows on the open request. The request revision is
///     compared on the request; the independent selection owner is then created at its own first revision.
/// </summary>
sealed class RecordSampleSelectionHandler(SampleSelectionAdmission admission)
    : IRequestHandler<RecordSampleSelection, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<RecordSampleSelection> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!AuditorRequestCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return ValueTask.FromResult(AuditorCommands.Forbidden<OperationAcceptedResponse>(
                "Recording a sample selection requires a personal HTTP actor."));
        return admission.AdmitAsync(context, actorMemberId, actorDisplay, "RecordSampleSelection",
            AuditorCommands.Digest(request), request.TenantId, request.ProgramId, request.ExaminationId,
            request.AuditorRequestId, request.ExpectedRequestRevision, request.SelectionId, null, request.PopulationId,
            request.PopulationVersion, request.PopulationRowIds, request.SelectionMethod, request.Source,
            request.ExternalReference, null, ct);
    }
}
