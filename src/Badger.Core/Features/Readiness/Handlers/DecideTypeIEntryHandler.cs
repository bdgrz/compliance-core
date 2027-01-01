using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Processes;
namespace Badger.Features.Readiness.Handlers;

/// <summary>
///     Admits the acting member's own Type I entry sign-off; HTTP-only, never an MCP tool. The decision seals the latest
///     adoption and the gap plans and is acknowledged with 202; <c>ReadinessDecisionProcess</c> records it once every
///     gap plan is held and the single approved-entry slot is still free.
/// </summary>
sealed class DecideTypeIEntryHandler(ReadinessDecisionAdmission admission)
    : IRequestHandler<DecideTypeIEntry, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<DecideTypeIEntry> context,
        CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return ValueTask.FromResult(Result<OperationAcceptedResponse>.Failure(new RequestError(
                RequestErrorKind.Forbidden, "Type I entry sign-off requires personal HTTP submission.")));
        var request = context.Request;
        return admission.AdmitAsync(ReadinessDecisionKind.TypeIEntry, context, request, request.CommandId,
            request.TenantId, request.ProgramId, request.AssessmentId, request.ExpectedRevision, request.Outcome,
            request.Rationale, request.AcknowledgedGapIds ?? [], request.SeparationOfDutiesWaiverId, ct);
    }
}
