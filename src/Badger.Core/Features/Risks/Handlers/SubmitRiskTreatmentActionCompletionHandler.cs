using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Services;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Risks.Handlers;

/// <summary>
///     Records that treatment work reached its target state, citing fulfilled evidence requests. The action stays
///     incomplete until an independent review accepts the exact submission, and a rejected completion can only be
///     resubmitted as a new operation. The command id is the submission identity.
/// </summary>
public sealed class SubmitRiskTreatmentActionCompletionHandler(NativeOperationExecutor operations,
    IAggregateReader reader, IImmutableContentStore content, TimeProvider clock)
    : IRequestHandler<SubmitRiskTreatmentActionCompletion, RiskTreatmentActionCompletionRegistration>
{
    public async ValueTask<Result<RiskTreatmentActionCompletionRegistration>> HandleAsync(
        IRequestContext<SubmitRiskTreatmentActionCompletion> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Fail(new RequestError(RequestErrorKind.Forbidden, "Risk sign-off requires a personal HTTP invocation."));
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty || request.RiskId == Uuid.Empty ||
            request.CommandId == Uuid.Empty || request.ActionId == Uuid.Empty || request.ExpectedRevision < 0)
            return Fail(new RequestError(RequestErrorKind.Validation,
                "A completion requires a command id, an action id and a non-negative expected revision."));
        var actor = RiskActor.From(context.Actor, request.TenantId);
        var actorReference = ActorReference.ForMember(actor.MemberId, actor.Display);
        var now = clock.GetUtcNow();
        var snapshot = new RiskTreatmentAction(request.TenantId, request.ProgramId,
            request.RiskId, request.ActionId, request.CommandId);
        var provenance = FindingContent.Provenance(request.CommandId, "SubmitRiskTreatmentActionCompletion",
            snapshot.Stream, actorReference, (ulong)request.ExpectedRevision, FindingCommands.Digest(request), now) with
        { FirstOwner = snapshot.Stream };
        var binding = AcceptedOperationBinding.Of(provenance);

        ImmutableContentRef? evidenceManifest = null;
        FirstResponseDescriptor? response = null;
        ImmutableContentRef? result = null;

        try
        {
            var outcome = await operations.ExecuteAsync(new NativeOperation<RiskTreatmentAction>(binding,
                () => new RiskTreatmentAction(request.TenantId, request.ProgramId, request.RiskId, request.ActionId,
                    request.CommandId),
                action => action.Acceptance,
                async (action, token) =>
                {
                    try
                    {
                        var risk = await RiskOwnerResolution.RequireRiskAsync(reader, request.TenantId, request.ProgramId,
                            request.RiskId, token).ConfigureAwait(false);
                        if (!risk.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(risk.Error!);
                        var prepared = action.PrepareSubmit(request.ExpectedRevision);
                        if (!prepared.IsSuccess)
                            return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                        var evidence = RiskCommands.Distinct(request.EvidenceRequestIds);
                        if (request.CommandId == Uuid.Empty || RiskCommands.InvalidText(request.Summary) || evidence.Count == 0)
                            return Result<FirstResponseDescriptor>.Failure(CommandFailure.InvalidContent(
                                "A completion requires a summary of at most 4000 characters and at least one evidence request.")
                                .ToRequestError());
                        foreach (var id in evidence)
                        {
                            var cited = await reader.HydrateAsync(new EvidenceRequest(request.TenantId, request.ProgramId, id), token)
                                .ConfigureAwait(false);
                            if (cited.Status != EvidenceRequest.Fulfilled)
                                return Result<FirstResponseDescriptor>.Failure(CommandFailure.StateConflict(
                                    "Every cited evidence request must be fulfilled before completion is submitted.")
                                    .ToRequestError());
                        }

                        evidenceManifest = await FindingContent.WriteAsync<IReadOnlyList<Uuid>>(content, request.TenantId,
                            RiskContent.SubmittedEvidenceSchema, evidence, token).ConfigureAwait(false);
                        (response, result) = await FindingContent.FreezeAsync(content, request.TenantId,
                            RiskContent.CompletionRegistrationSchema,
                            new RiskTreatmentActionCompletionRegistration(request.CommandId, action.Revision + 1), token)
                            .ConfigureAwait(false);
                        return Result<FirstResponseDescriptor>.Success(response!);
                    }
                    catch (ImmutableContentIntegrityException failure)
                    {
                        return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                            "The exact treatment action source content cannot be verified.",
                            failure is ImmutableContentUnavailableException));
                    }
                },
                (RiskTreatmentAction action, ImmutableContentRef frozen) => action.Submit(provenance,
                    request.Summary.Trim(), evidenceManifest!, actor.MemberId, actorReference, now, frozen, result!)),
                context, ct).ConfigureAwait(false);
            return await FindingContent.ResponseAsync<RiskTreatmentActionCompletionRegistration>(content, request.TenantId,
                outcome, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException failure)
        {
            return Result<RiskTreatmentActionCompletionRegistration>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact treatment action content cannot be verified.", failure is ImmutableContentUnavailableException));
        }
    }

    static Result<RiskTreatmentActionCompletionRegistration> Fail(RequestError error) =>
        Result<RiskTreatmentActionCompletionRegistration>.Failure(error);
}
