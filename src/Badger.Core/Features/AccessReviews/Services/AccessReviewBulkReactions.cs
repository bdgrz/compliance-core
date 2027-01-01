using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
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
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.AccessReviews.Services;

/// <summary>What the cancellation and settlement reactors of a batch read before they dispatch a receiver.</summary>
static class AccessReviewBulkReactions
{
    /// <summary>
    ///     The tenant, the frozen intent and the admission fact a batch fact derives from. A fact that is not visible
    ///     yet is transient; the receivers verify the same admission, so nothing here is trusted on its own.
    /// </summary>
    public static async Task<(Uuid Tenant, BulkAccessDecisionIntent Intent, NativeFactReference Source)> ResolveAsync(
        string realm, ImmutableContentRef intentReference, IImmutableContentStore content, IAggregateReader reader,
        CancellationToken ct)
    {
        var tenant = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        BulkAccessDecisionIntent intent;
        try
        {
            intent = await AccessReviewContent.ReadAsync<BulkAccessDecisionIntent>(content, tenant, intentReference, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen bulk decision cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        var campaign = await reader.HydrateAsync(new AccessReviewCampaign(tenant, intent.CampaignId, selectedRootId: intent.DecisionBatchId), ct)
            .ConfigureAwait(false);
        if (campaign.AdmittedFor(intent.DecisionBatchId) is not { } admitted)
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "The admitted bulk decision is not visible yet.", true));
        return (tenant, intent, BulkReceiverSupport.Admission(campaign, admitted));
    }

    /// <summary>The selected items of a batch in canonical key order.</summary>
    public static async Task<IReadOnlyList<BulkAccessDecisionItemIntent>> ItemsAsync(AccessReviewManifests manifests,
        string realm, BulkAccessDecisionIntent intent, CancellationToken ct)
    {
        try
        {
            return [.. (await manifests.BulkItemsAsync(realm, intent.Items, ct).ConfigureAwait(false)).Values
                .OrderBy(static item => item.ItemOwner.Resource, Badger.Features.Kernel.Services.StreamKeyOrder.Instance)];
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The frozen bulk decision cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }
    }
}
