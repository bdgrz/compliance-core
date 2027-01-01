using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Processes;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.NativeOperations.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.AccessReviews.Tests;

/// <summary>Builds access review launch and completion facts with their verified content for projector and baseline tests.</summary>
static class AccessReviewCampaignFacts
{
    internal static Uuid ItemId(AccessReviewCampaignView campaign, string subject, string entitlement) =>
        Assert.Single(campaign.Items, item => item.Item.ProviderSubjectId == subject &&
                                              item.Item.ProviderEntitlementId == entitlement).Item.ItemId;

    public static IImmutableContentStore NewStore() =>
        new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));

    public static OperationProvenance Provenance(Uuid tenantId, Uuid campaignId, Uuid logicalId, string kind,
        ActorReference actor, DateTimeOffset at) => new(logicalId, logicalId, null, kind, actor,
        AccessReviewEffects.CampaignStream(tenantId, campaignId), "initial", null, new string('d', 64), at,
        AccessReviewEffects.CampaignStream(tenantId, campaignId), AccessReviewEffects.CampaignStream(tenantId, campaignId),
        AccessReviewEffects.CampaignStream(tenantId, campaignId));

    public static async Task<AccessReviewCampaignLaunched> LaunchedAsync(IImmutableContentStore content, Uuid tenantId,
        Uuid campaignId, string name, DateTimeOffset deadline, Uuid snapshotId, string contentSha256,
        IReadOnlyList<AccessReviewerView> reviewers, IReadOnlyList<AccessReviewItemView> items, ActorReference actor,
        DateTimeOffset launchedAt, Uuid? programId = null, Uuid? remediationOwnerMemberId = null,
        string instructions = "Review")
    {
        var realm = tenantId.ToString();
        var reviewersRef = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
            AccessReviewContent.ReviewersSchema, reviewers);
        var itemsRef = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), AccessReviewContent.ItemsSchema, items);
        var manifest = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), AccessReviewItemIntentManifest.Schema,
            new AccessReviewItemIntentManifest([]));
        var (response, result) = await AccessReviewContent.FreezeOkAsync(content, tenantId,
            AccessReviewContent.RegistrationSchema, new AccessReviewCampaignRegistration(campaignId, snapshotId,
                contentSha256, items.Count), CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, realm, response);
        return new AccessReviewCampaignLaunched(tenantId, campaignId, name, instructions, deadline, snapshotId,
            contentSha256, reviewersRef, itemsRef, manifest, actor, launchedAt, programId, remediationOwnerMemberId,
            Provenance(tenantId, campaignId, campaignId, "LaunchAccessReviewCampaign", actor, launchedAt), first, result);
    }

    public static async Task<AccessReviewCampaignCompleted> CompletedAsync(IImmutableContentStore content, Uuid tenantId,
        Uuid campaignId, long revision, AccessReviewCampaignCompletionView completion, ActorReference actor)
    {
        var realm = tenantId.ToString();
        var completionRef = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
            AccessReviewContent.CompletionSchema, completion);
        var proofs = await content.WriteJsonAsync<IReadOnlyList<AccessReviewItemCompletionProof>>(realm,
            Uuid.CreateVersion4(), AccessReviewContent.ItemProofsSchema, []);
        var intent = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), ClosureIntent.Schema, new UnitResult());
        var result = await AccessReviewContent.WriteResultAsync(content, tenantId,
            AccessReviewContent.CompletionViewSchema, completionRef, CancellationToken.None);
        return new AccessReviewCampaignCompleted(tenantId, campaignId, revision, completionRef,
            Provenance(tenantId, campaignId, Uuid.CreateVersion4(), "CompleteAccessReviewCampaignClosure", actor,
                completion.CompletedAt), 1, proofs, intent, null, result);
    }

    /// <summary>
    ///     Saves a launched campaign and its materialized items through the real executor, so every fact carries
    ///     committed metadata. Items are materialized unless <paramref name="materialize" /> is false.
    /// </summary>
    public static async Task SeedLaunchedAsync(IServiceProvider provider, Uuid tenantId, Uuid campaignId,
        IReadOnlyList<AccessReviewerView> reviewers, IReadOnlyList<AccessReviewItemView> items, ActorReference actor,
        DateTimeOffset now, Uuid? programId = null, Uuid? remediationOwnerMemberId = null,
        string name = "Payroll review", bool materialize = true,
        DateTimeOffset? deadline = null)
    {
        var content = provider.GetRequiredService<IImmutableContentStore>();
        var realm = tenantId.ToString();
        var stream = AccessReviewEffects.CampaignStream(tenantId, campaignId);
        var provenance = Provenance(tenantId, campaignId, campaignId, "LaunchAccessReviewCampaign", actor, now);
        var header = new DurableIntentHeader(campaignId, stream, stream, stream, actor, "initial", null,
            provenance.AuthoredIntentSha256, now);
        var proof = new NativeFactReference(new EventStreamAddress(realm, "population-snapshots",
            campaignId.ToString()), Uuid.CreateVersion4(), 1);
        var selections = new List<AccessReviewItemSelection>();
        foreach (var item in items.OrderBy(static item => item.ItemId.ToString(), StringComparer.Ordinal))
        {
            var entry = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
                AccessReviewContent.ItemEntrySchema, item);
            var intent = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
                AccessReviewItemCreationIntent.Schema, new AccessReviewItemCreationIntent(header, campaignId, 1,
                    item.ItemId, item.SystemInstanceId, entry, item.ReviewerMemberId,
                    AccessReviewEffects.ReviewerEpisode(campaignId, item.ItemId), proof));
            selections.Add(new AccessReviewItemSelection(item.ItemId, intent));
        }

        var reviewersRef = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
            AccessReviewContent.ReviewersSchema, reviewers);
        var itemsRef = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), AccessReviewContent.ItemsSchema, items);
        var manifest = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(), AccessReviewItemIntentManifest.Schema,
            new AccessReviewItemIntentManifest(selections));
        var (response, result) = await AccessReviewContent.FreezeOkAsync(content, tenantId,
            AccessReviewContent.RegistrationSchema, new AccessReviewCampaignRegistration(campaignId,
                Uuid.CreateVersion4(), new string('a', 64), items.Count), CancellationToken.None);
        var first = await FirstResponses.FreezeAsync(content, realm, response);
        await ProgramManagementServices.SeedAsync(provider, new AccessReviewCampaign(tenantId, campaignId, campaignId),
            campaign => campaign.Launch(provenance, name, "Review", deadline ?? now.AddDays(7), Uuid.CreateVersion4(),
                new string('a', 64), reviewersRef, itemsRef, manifest, actor, now, programId, remediationOwnerMemberId,
                first, result));
        if (!materialize)
            return;
        var launch = (await ProgramManagementServices.HydrateAsync(provider,
            new AccessReviewCampaign(tenantId, campaignId))).Launched!;
        foreach (var selection in selections)
        {
            var itemStream = AccessReviewEffects.ItemStream(tenantId, campaignId, selection.ItemId);
            var opened = new OperationProvenance(Uuid.CreateVersion4(), campaignId, launch.Metadata.EventId,
                nameof(MaterializeAccessReviewItem), actor, itemStream, "initial", null, provenance.AuthoredIntentSha256,
                now, itemStream, itemStream, stream);
            await ProgramManagementServices.SeedAsync(provider,
                new AccessReviewItem(tenantId, campaignId, selection.ItemId),
                item => item.Materialize(opened, selection.Intent));
        }
    }
}
