using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.PolicyDistribution.Tests;

[Trait("Category", "CassieIntegration")]
[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class CampaignAcceptedRetryTests
{
    [Fact]
    public async Task ShouldReplayFrozenAcceptanceAndEnforceCurrentPersonalAuthorityGivenUnavailableAudienceBodies()
    {
        // Arrange
        var content = new AudienceFailure(new FitzKvImmutableContentStore(new InMemoryKvClient()));
        await using var host = await CampaignHost.CreateAsync(content: content);
        await host.SeedAsync();
        var campaignId = await host.LaunchAsync();
        var request = host.Acknowledge(campaignId, host.LearnerPerson, 1);
        var accepted = await host.SendAsync(request, host.Learner);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        var before = await host.CampaignAsync(campaignId);
        content.BlockAudience = true;
        host.Clock.Advance(TimeSpan.FromHours(2));

        // Act
        var replay = await host.SendAsync(request, host.Learner);
        await PersonLinkProcess.UnlinkAsync(host.Provider, host.Tenant, host.LearnerPerson, host.Learner,
            TestContext.Current.CancellationToken);
        await PersonLinkProcess.LinkAsync(host.Provider, host.Tenant, host.LearnerPerson, Uuid.CreateVersion4(),
            TestContext.Current.CancellationToken);
        var denied = await host.SendAsync(request, host.Learner);
        var after = await host.CampaignAsync(campaignId);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(accepted.Value, replay.Value);
        Assert.Equal(RequestErrorKind.Forbidden, denied.Error?.Kind);
        Assert.Equal(0, content.BlockedReads);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        Assert.Single(after.Admitted);
        Assert.Empty(await host.EventsAsync<PolicyAcknowledgementRecorded>(
            PolicyCampaignParticipant.StreamOf(host.Tenant, campaignId, host.LearnerPerson)));
    }

    sealed class AudienceFailure(IImmutableContentStore inner) : IImmutableContentStore
    {
        public bool BlockAudience { get; set; }
        public int BlockedReads { get; private set; }

        public Task<ImmutableContentRef> WriteVerifiedAsync(string realm, Uuid contentId, string schema, string mediaType,
            ReadOnlyMemory<byte> bytes, CancellationToken ct = default) =>
            inner.WriteVerifiedAsync(realm, contentId, schema, mediaType, bytes, ct);

        public Task<ReadOnlyMemory<byte>> ReadVerifiedAsync(string realm, ImmutableContentRef reference, CancellationToken ct = default)
        {
            if (BlockAudience && reference.Schema is PolicyCampaignContent.TeamsSchema or PolicyCampaignContent.EntriesSchema or
                PolicyCampaignContent.AmendmentsSchema)
            {
                BlockedReads++;
                throw new ImmutableContentUnavailableException("Current audience business bodies are unavailable.");
            }
            return inner.ReadVerifiedAsync(realm, reference, ct);
        }
    }
}
