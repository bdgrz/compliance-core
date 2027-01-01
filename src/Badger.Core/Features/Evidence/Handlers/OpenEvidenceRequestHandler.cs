using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.Controls.Readers;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Handlers;

/// <summary>
///     Opens an evidence request for an active client member, optionally tied to a control in the program. The request
///     id is the logical operation: an exact retry returns the frozen original request even after later changes, and a
///     different intent under the same id conflicts.
/// </summary>
public sealed class OpenEvidenceRequestHandler(NativeOperationExecutor operations, IAggregateReader reader, ControlReader controlSources,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<OpenEvidenceRequest, EvidenceRequestView>
{
    public ValueTask<Result<EvidenceRequestView>> HandleAsync(IRequestContext<OpenEvidenceRequest> context,
        CancellationToken ct) =>
        ControlSourceFailures.ClassifyAsync(() => HandleCoreAsync(context, ct));

    async ValueTask<Result<EvidenceRequestView>> HandleCoreAsync(IRequestContext<OpenEvidenceRequest> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.EvidenceRequestId == Uuid.Empty)
            return Result<EvidenceRequestView>.Failure(new RequestError(RequestErrorKind.Validation,
                "An evidence request requires its request id."));
        var actor = OperationsActor.From(context.Actor, request.TenantId);
        var actorReference = ActorReference.ForMember(actor.MemberId, actor.Display);
        var now = clock.GetUtcNow();
        var snapshot = new EvidenceRequest(request.TenantId, request.ProgramId,
            request.EvidenceRequestId, request.EvidenceRequestId);
        var provenance = FindingContent.Provenance(request.EvidenceRequestId, "OpenEvidenceRequest", snapshot.Stream,
            actorReference, null, FindingCommands.Digest(request), now) with
        { FirstOwner = snapshot.Stream };
        var binding = AcceptedOperationBinding.Of(provenance);

        EvidenceRequestTerms? terms = null;
        FirstResponseDescriptor? response = null;
        ImmutableContentRef? result = null;
        async ValueTask<Result<FirstResponseDescriptor>> PrepareAsync(EvidenceRequest owner, CancellationToken token)
        {
            var prepared = owner.PrepareOpen();
            if (!prepared.IsSuccess)
                return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            var invalid = EvidenceRequestRules.ValidateOpen(request.Title, request.Instructions, request.OwnerMemberId,
                request.ControlId, request.DueOn, now);
            if (invalid is not null)
                return Result<FirstResponseDescriptor>.Failure(invalid.ToRequestError());
            if (!await FindingCommands.IsActiveMemberAsync(reader, request.TenantId, request.OwnerMemberId, token)
                    .ConfigureAwait(false))
                return Result<FirstResponseDescriptor>.Failure(FindingCommands.InactiveOwner());
            if (request.ControlId is { } controlId)
            {
                var control = await controlSources.ReadAsync(request.TenantId, request.ProgramId, controlId, token)
                    .ConfigureAwait(false);
                if (!control.IsCreated || control.ProgramId != request.ProgramId)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Validation,
                        "The control was not found in this program."));
            }

            terms = new EvidenceRequestTerms(request.Title.Trim(), request.Instructions.Trim(), request.OwnerMemberId,
                request.DueOn, request.ControlId, actorReference, now);
            var view = new EvidenceRequestView(request.TenantId, request.ProgramId, request.EvidenceRequestId, 1,
                terms.Title, terms.Instructions, terms.OwnerMemberId, terms.DueOn, terms.ControlId,
                EvidenceRequest.Open, actorReference, now, null, null, null, null, null, null);
            (response, result) = await FindingContent.FreezeAsync(content, request.TenantId,
                EvidenceRequestRules.ViewSchema, view, token).ConfigureAwait(false);
            return Result<FirstResponseDescriptor>.Success(response!);
        }

        var outcome = await operations.ExecuteAsync(new NativeOperation<EvidenceRequest>(binding,
            () => new EvidenceRequest(request.TenantId, request.ProgramId, request.EvidenceRequestId,
                request.EvidenceRequestId),
            evidenceRequest => evidenceRequest.Acceptance,
            PrepareAsync,
            (EvidenceRequest evidenceRequest, ImmutableContentRef frozen) =>
                evidenceRequest.OpenRequest(provenance, terms!, frozen, result!)), context, ct).ConfigureAwait(false);
        return await FindingContent.ResponseAsync<EvidenceRequestView>(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }
}
