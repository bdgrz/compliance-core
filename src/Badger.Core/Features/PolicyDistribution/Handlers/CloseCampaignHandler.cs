using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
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
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Handlers;

/// <summary>
///     Accepts the closure of a campaign. The acceptance is the root native fact of the campaign owner: it seals result
///     admission on the open generation and freezes the complete admitted participant results and the exact
///     participant uses to hold, before the fixed 202 acknowledgment is frozen. <c>PolicyCampaignClosureProcess</c>
///     then drains the admitted results, holds the participants, freezes the totals and settles the uses. An exact
///     retry replays the original acknowledgment even after the closure completed.
/// </summary>
sealed class CloseCampaignHandler(NativeOperationExecutor operations, CampaignSource campaigns,
    IImmutableContentStore content, TimeProvider clock) : IRequestHandler<CloseCampaign, OperationAcceptedResponse>
{
    const string CommandKind = "CloseCampaign";

    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(IRequestContext<CloseCampaign> context,
        CancellationToken ct) =>
        PolicyCampaignFailures.ClassifyAsync(() => HandleCoreAsync(context, ct), ct);

    async ValueTask<Result<OperationAcceptedResponse>> HandleCoreAsync(IRequestContext<CloseCampaign> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ExpectedRevision < 0)
            return Failure(RequestErrorKind.Validation,
                "A closure requires a command id and a non-negative expected revision.");
        var actor = PolicyActor.From(context, request.TenantId);
        var now = clock.GetUtcNow();
        var stream = new PolicyDistributionCampaign(request.TenantId, request.CampaignId).Stream;
        var provenance = PolicyCampaignContent.Provenance(request.CommandId, CommandKind, stream,
            stream, actor.Reference, request.ExpectedRevision, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);

        ImmutableContentRef? intent = null;
        PolicyCampaignPreparedCut? preparedCut = null;
        var outcome = await operations.ExecuteAsync(new NativeOperation<PolicyDistributionCampaign>(binding,
            () => new PolicyDistributionCampaign(request.TenantId, request.CampaignId, request.CommandId),
            owner => owner.Acceptance, async (owner, token) =>
            {
                preparedCut = PolicyCampaignPreparedCut.Capture(owner);
                if (!owner.IsLaunched || owner.ProgramId != request.ProgramId)
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.NotFound, "The campaign was not found."));
                var source = await campaigns.StateOfAsync(owner, token).ConfigureAwait(false);
                if (!source.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(source.Error!);
                if (CampaignRules.CheckClosure(source.Value, request, DateOnly.FromDateTime(now.UtcDateTime)) is { } failure)
                    return Result<FirstResponseDescriptor>.Failure(failure.ToRequestError());
                intent = await FreezeAsync(source.Value, request, provenance, now, token).ConfigureAwait(false);
                var response = await PolicyCampaignContent.AcceptedResponseAsync(content, request.TenantId, request.CommandId,
                    now, token).ConfigureAwait(false);
                var prepared = owner.PrepareOpenAdmission(request.ExpectedRevision);
                return prepared.IsSuccess ? Result<FirstResponseDescriptor>.Success(response)
                    : Result<FirstResponseDescriptor>.Failure(prepared.Error!);
            },
            (PolicyDistributionCampaign owner, ImmutableContentRef frozen) =>
            {
                var guarded = owner.PrepareOpenAdmission(request.ExpectedRevision);
                if (!guarded.IsSuccess)
                    return guarded;
                return preparedCut is null || !preparedCut.Matches(owner)
                    ? PolicyCampaignPreparedCut.Changed()
                    : owner.AcceptClosure(provenance, intent!, frozen);
            }), context, ct).ConfigureAwait(false);
        return await PolicyCampaignContent.AcknowledgmentAsync(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    /// <summary>
    ///     Freezes the complete admitted results and, per participant that has any, the exact use to hold: the number of
    ///     results the participant must have applied and the admission of the last one.
    /// </summary>
    internal async Task<ImmutableContentRef> FreezeAsync(CampaignState state, CloseCampaign request,
        OperationProvenance provenance, DateTimeOffset now, CancellationToken ct)
    {
        var campaign = state.Campaign;
        var tenantId = campaign.TenantId;
        var streams = state.Roster.Order.ToDictionary(
            member => PolicyCampaignParticipant.StreamOf(tenantId, campaign.Id, member.PersonId),
            member => member.PersonId);
        var admitted = campaign.Admitted.Select(fact => new CampaignAdmittedResult(fact.Operation.RootOperationId,
            streams[fact.Operation.AffectedOwner], PolicyDistributionCampaign.KindOf(fact),
            NativeFactReference.Of(campaign.Stream, fact))).ToArray();
        var requirements = new List<SourceUseRequirement>();
        foreach (var group in admitted.GroupBy(static result => result.PersonId))
        {
            var stream = PolicyCampaignParticipant.StreamOf(tenantId, campaign.Id, group.Key);
            var results = group.ToArray();
            var required = await PolicyCampaignContent.WriteAsync(content, tenantId,
                PolicyCampaignContent.AdmittedResultsSchema, (IReadOnlyList<CampaignAdmittedResult>)results, ct)
                .ConfigureAwait(false);
            requirements.Add(new SourceUseRequirement(stream, results[^1].Admission, (ulong)results.Length,
                SourceUsePurpose.CampaignClosure, required));
        }

        requirements.Sort(static (left, right) => StreamKeyOrder.Instance.Compare(left.SourceOwner.Resource,
            right.SourceOwner.Resource));
        var children = await PolicyCampaignContent.WriteManifestAsync(content, tenantId,
            PolicyCampaignContent.AdmittedResultSchema, admitted, SelectionOrder.Authored, ct).ConfigureAwait(false);
        var uses = await PolicyCampaignContent.WriteManifestAsync(content, tenantId, SourceUseRequirement.Schema,
            requirements, SelectionOrder.CanonicalKey, ct).ConfigureAwait(false);
        var decision = await PolicyCampaignContent.WriteAsync(content, tenantId,
            PolicyCampaignContent.CloseCommandSchema, request, ct).ConfigureAwait(false);
        var header = PolicyCampaignContent.HeaderOf(provenance, campaign.Stream, campaign.Stream, now);
        return await PolicyCampaignContent.WriteAsync(content, tenantId, ClosureIntent.Schema,
            new ClosureIntent(header, ClosureParentKind.PolicyCampaign, campaign.Id, (ulong)campaign.Generation,
                children, decision, uses, null), ct).ConfigureAwait(false);
    }

    static Result<OperationAcceptedResponse> Failure(RequestErrorKind kind, string message) =>
        Result<OperationAcceptedResponse>.Failure(new RequestError(kind, message));
}
