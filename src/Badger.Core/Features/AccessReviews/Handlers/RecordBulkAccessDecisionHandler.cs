using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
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
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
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
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Handlers;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>
///     Admits the reviewer's complete bulk decision on the campaign against the campaign's own revision and returns the
///     fixed 202 acknowledgment; HTTP-only. It admits only the exact previewed selection: the request must name
///     every eligible item of the preview and present its token, and the frozen intent keeps each selected item's own
///     head (its revision and event) so a changed item conflicts before any decision can publish. The independent
///     <see cref="AccessReviewDecisionBatch" /> is created from the admission at its own revision zero; nothing here
///     compares the campaign revision with it. An exact retry replays the original acknowledgment even after the batch
///     published or the campaign completed.
/// </summary>
public sealed class RecordBulkAccessDecisionHandler(NativeOperationExecutor operations, AccessReviewReader campaigns,
    IImmutableContentStore content, TimeProvider clock, RestrictedApplicationVisibility visibility,
    AccessReviewQueueEligibility eligibility)
    : IRequestHandler<RecordBulkAccessDecision, OperationAcceptedResponse>
{
    const string CommandKind = nameof(RecordBulkAccessDecision);

    public async ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<RecordBulkAccessDecision> context, CancellationToken ct)
    {
        try
        {
            return await HandleCoreAsync(context, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<OperationAcceptedResponse>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The exact campaign source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<Result<OperationAcceptedResponse>> HandleCoreAsync(
        IRequestContext<RecordBulkAccessDecision> context, CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Failure(RequestErrorKind.Forbidden, "Access review sign-off requires personal HTTP submission.");
        var request = context.Request;
        if (request.DecisionBatchId == Uuid.Empty || request.ExpectedCampaignRevision < 0)
            return Failure(RequestErrorKind.Validation,
                "A bulk decision requires a batch id and a non-negative expected campaign revision.");
        var itemIds = request.ItemIds ?? [];
        var actor = AccessReviewActor.From(context);
        var campaign = await campaigns.ReadCampaignIdentityAsync(request.TenantId, request.CampaignId, request.DecisionBatchId,
            ct).ConfigureAwait(false);
        if (!await RestrictedAccessReviewVisibility.CanReadCampaignItemsAsync(visibility, request.TenantId,
                actor.UserId, campaign, itemIds, ct).ConfigureAwait(false))
            return Failure(RequestErrorKind.NotFound, "The review items were not found.");

        var now = clock.GetUtcNow();
        var stream = campaign.Campaign.Stream;
        var provenance = AccessReviewEffects.Root(request.DecisionBatchId, CommandKind, stream, actor.Reference,
            request.ExpectedCampaignRevision, AuthoredIntentDigest.Compute(request), now);
        var binding = AcceptedOperationBinding.Of(provenance);
        FirstResponseDescriptor? response = null;
        ImmutableContentRef? intent = null;
        AccessReviewPreparedCut? preparedCut = null;

        var outcome = await operations.ExecuteAsync(new NativeOperation<AccessReviewCampaign>(binding,
            () => new AccessReviewCampaign(request.TenantId, request.CampaignId, request.DecisionBatchId),
            owner => owner.Acceptance,
            async (owner, prepareCt) =>
            {
                var prepared = owner.PrepareBulkAdmission(request.ExpectedCampaignRevision);
                if (!prepared.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(prepared.Error!);
                var preparedCampaign = await campaigns.ReadCampaignAsync(request.TenantId, owner, prepareCt)
                    .ConfigureAwait(false);
                foreach (var itemId in itemIds.Distinct())
                {
                    if (preparedCampaign.FindItem(itemId) is not { } item || preparedCampaign.CurrentReviewerMemberId(itemId) != actor.MemberId ||
                        preparedCampaign.Launched?.ProgramId is { } programId &&
                        !await eligibility.CanReviewAsync(request.TenantId, programId, actor.MemberId, item.SystemInstanceId, prepareCt)
                            .ConfigureAwait(false))
                        return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.NotFound,
                            "The review items were not found among the reviewer's current queue access.");
                }
                if (!AccessReviewVocabulary.IsBoundedText(request.Rationale, 4000))
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Validation,
                        "A decision is keep, modify, revoke, or unable_to_determine with a rationale of at most 4000 characters.");
                var preview = BulkAccessDecisions.Preview(preparedCampaign, itemIds, request.Decision, actor.MemberId, actor.UserId);
                if (!preview.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(preview.Error!);
                if (preview.Value!.Rejected.Count > 0 || preview.Value.Eligible.Count != itemIds.Count ||
                    !string.Equals(preview.Value.PreviewToken, request.PreviewToken, StringComparison.Ordinal))
                    return AccessReviewOutcome.Failure<FirstResponseDescriptor>(RequestErrorKind.Conflict,
                        "The bulk decision no longer matches its preview; preview it again.");
                if (preview.Value.Eligible.Any(item => preparedCampaign.State(item.ItemId) is not { Materialized: true }))
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "A selected review item has not been materialized yet; retry shortly.", true));
                intent = await FreezeIntentAsync(request, preparedCampaign, provenance, [.. preview.Value.Eligible.Select(
                static item => item.ItemId)], now, prepareCt).ConfigureAwait(false);
                response = await AccessReviewContent.AcceptedResponseAsync(content, request.TenantId,
                    request.DecisionBatchId, now, prepareCt).ConfigureAwait(false);

                preparedCut = AccessReviewPreparedCut.Capture(owner);
                return Result<FirstResponseDescriptor>.Success(response!);
            },
            (AccessReviewCampaign owner, ImmutableContentRef acknowledgment) =>
            {
                if (preparedCut?.Matches(owner) != true)
                    return AccessReviewPreparedCut.Changed();
                return owner.AdmitBulkDecision(provenance, intent!, acknowledgment);
            }), context, ct).ConfigureAwait(false);
        return await AccessReviewContent.AcknowledgmentAsync(content, request.TenantId, outcome, ct)
            .ConfigureAwait(false);
    }

    async Task<ImmutableContentRef> FreezeIntentAsync(RecordBulkAccessDecision request,
        AccessReviewCampaignSnapshot campaign, OperationProvenance provenance, IReadOnlyList<Uuid> itemIds,
        DateTimeOffset now, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var items = new SortedDictionary<string, BulkAccessDecisionItemIntent>(StreamKeyOrder.Instance);
        foreach (var itemId in itemIds)
        {
            var state = campaign.State(itemId)!;
            var stream = AccessReviewEffects.ItemStream(tenantId, request.CampaignId, itemId);
            var proofs = await ManifestAsync<BulkItemEligibilityProof>(tenantId, BulkItemEligibilityProof.Schema,
                [new BulkItemEligibilityProof(state.Latest!)], ct).ConfigureAwait(false);
            items.Add(stream.Resource, new BulkAccessDecisionItemIntent(itemId, stream, (ulong)state.Revision,
                state.CurrentReviewerMemberId, AccessReviewEffects.ReviewerEpisode(request.CampaignId, itemId), proofs));
        }

        var selection = await ManifestAsync(tenantId, BulkAccessDecisionItemIntent.Schema, [.. items.Values], ct)
            .ConfigureAwait(false);
        var header = new DurableIntentHeader(request.DecisionBatchId, provenance.Owner, provenance.Owner,
            provenance.Owner, provenance.Actor, provenance.Episode, provenance.OriginalExpectedRevision,
            provenance.AuthoredIntentSha256, now);
        return await AccessReviewContent.WriteAsync(content, tenantId, BulkAccessDecisionIntent.Schema,
            new BulkAccessDecisionIntent(header, request.CampaignId, (ulong)AccessReviewEffects.Generation,
                request.DecisionBatchId, (ulong)request.ExpectedCampaignRevision, request.PreviewToken, selection,
                request.Decision, request.Rationale.Trim()), ct).ConfigureAwait(false);
    }

    async Task<ImmutableSelectionManifest> ManifestAsync<T>(Uuid tenantId, string itemSchema, T[] items,
        CancellationToken ct) where T : notnull
    {
        var reference = await AccessReviewContent.WriteAsync<IReadOnlyList<T>>(content, tenantId, itemSchema, items, ct)
            .ConfigureAwait(false);
        return new ImmutableSelectionManifest(reference, itemSchema, items.Length, SelectionOrder.CanonicalKey,
            reference.Sha256);
    }

    static Result<OperationAcceptedResponse> Failure(RequestErrorKind kind, string message) =>
        AccessReviewOutcome.Failure<OperationAcceptedResponse>(kind, message);
}
