using System.Security.Claims;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Policies.Readers;
using Badger.Features.Policies.Rules;
using Badger.Features.PolicyDistribution.Readers;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SourceUse.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Policies.Handlers;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Policies.Tests;

public sealed class FitzPolicyDirectoryTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid AuthorId = Uuid.CreateVersion4();
    static readonly Uuid ReviewerId = Uuid.CreateVersion4();
    static readonly Uuid ApproverId = Uuid.CreateVersion4();
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);

    static PolicyContent Content(string title, int cadence = 12) => new(title, "Purpose",
        PolicyAudience.CoreSecurity, null, cadence, "Body", null, "Owner", []);

    static ActorReference Actor(Uuid memberId) => ActorReference.ForMember(memberId, "Member");

    [Fact]
    public async Task ShouldReadOnlyMatchingCampaignsGivenLargeUnrelatedProgramPopulation()
    {
        // Arrange
        var client = new CountingKvClient(new InMemoryKvClient());
        var directory = new FitzCampaignDirectory(client);
        var policyId = Uuid.CreateVersion4();
        var matches = new[] { Launched(policyId, 1, Now), Launched(policyId, 1, Now.AddDays(1)) };
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity(FitzCampaignDirectory.ProjectorName,
                             EventStreamPattern.ForPattern(TenantId.ToString(),
                                 "policy-distribution-campaigns")), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var campaign in matches)
                await directory.ApplyAsync(campaign, TestContext.Current.CancellationToken);
            for (var i = 0; i < 405; i++)
                await directory.ApplyAsync(Launched(Uuid.CreateVersion4(), 1, Now.AddMinutes(i)), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(Launched(policyId, 2, Now), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(Launched(policyId, 1, Now) with { ProgramId = Uuid.CreateVersion4() }, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        client.ScannedRows = 0;

        // Act
        var found = await directory.ListForSubjectAsync(TenantId, ProgramId, policyId, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(matches.Select(static campaign => campaign.CampaignId).Order(), found.Order());
        Assert.Equal(matches.Length, client.ScannedRows);
        Assert.Empty(await directory.ListForSubjectAsync(Uuid.CreateVersion4(), ProgramId, policyId, 1, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldProjectLifecycleAndDeleteDiscardedDraftGivenPolicyEvents()
    {
        // Arrange
        await using var source = new PolicySourceFixture();
        var directory = new FitzPolicyDirectory(new InMemoryKvClient(), source.Policies);
        var policy = new PolicyRules(TenantId, Policy.IdFor(TenantId, ProgramId, "POL-B"));
        Assert.True(policy.Create(ProgramId, Uuid.CreateVersion4(), "POL-B", Content("Draft"),
            Actor(AuthorId), AuthorId, Now).IsSuccess);
        Assert.Null(policy.Revise(ProgramId, 1, Content("Reviewed", 6), Actor(AuthorId), AuthorId,
            Now));
        var review = Uuid.CreateVersion4();
        Assert.Null(policy.Review(ProgramId, 2, review, "accept", "Ok", Actor(ReviewerId),
            ReviewerId, Now));
        Assert.Null(policy.Approve(ProgramId, 2, Uuid.CreateVersion4(), review,
            new DateOnly(2026, 10, 1), true, "Ok", null, Actor(ApproverId), ApproverId, Now));
        Assert.Null(policy.ProposeSuccessor(ProgramId, 1, Content("Successor"), Actor(AuthorId),
            AuthorId, Now));
        var unused = new PolicyRules(TenantId, Policy.IdFor(TenantId, ProgramId, "POL-A"));
        Assert.True(unused.Create(ProgramId, Uuid.CreateVersion4(), "POL-A", Content("Unused"),
            Actor(AuthorId), AuthorId, Now).IsSuccess);
        Assert.Null(unused.Discard(ProgramId, 1, "Not needed", Actor(AuthorId), Now));
        var other = new Policy(TenantId, Uuid.CreateVersion4());
        await source.SeedAsync(policy);
        await source.SeedAsync(unused);
        var policyFacts = await source.FactsAsync(TenantId, policy.Id);
        var discardedFacts = await source.FactsAsync(TenantId, unused.Id);
        var malformed = await new PolicyProjectionFacts().FreezeAsync(new PolicyDraftDiscardedContent(TenantId,
            ProgramId, other.Id, 1, "Out of order", Actor(AuthorId), Now));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(TenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var ev in policyFacts.Concat(discardedFacts))
                await directory.ApplyAsync(ev, TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await directory.ApplyAsync(malformed, TestContext.Current.CancellationToken));
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var page = await directory.ListProgramAsync(TenantId, ProgramId, 50, null, TestContext.Current.CancellationToken);
        var alien = await directory.ListProgramAsync(Uuid.CreateVersion4(), ProgramId, 50, null, TestContext.Current.CancellationToken);

        // Assert
        var row = Assert.Single(page.Items);
        Assert.Equal("POL-B", row.Identifier);
        Assert.Equal("Reviewed", row.Title);
        Assert.Equal("approved", row.Status);
        Assert.Equal("draft", row.PendingStatus);
        Assert.Equal(1, row.CurrentVersion);
        Assert.Equal(3, row.Revision);
        Assert.Equal(new DateOnly(2027, 3, 30), row.NextReviewDueOn);
        Assert.Empty(alien.Items);
    }

    [Fact]
    public async Task ShouldListRetiredSummaryAndKeepVersionHistoryGivenSuccessorRetirement()
    {
        // Arrange
        await using var source = new PolicySourceFixture();
        var directory = new FitzPolicyDirectory(new InMemoryKvClient(), source.Policies);
        var policy = new PolicyRules(TenantId, Policy.IdFor(TenantId, ProgramId, "POL-HISTORY"));
        Assert.True(policy.Create(ProgramId, Uuid.CreateVersion4(), "POL-HISTORY",
            Content("Initial"), Actor(AuthorId), AuthorId, Now).IsSuccess);
        var firstReview = Uuid.CreateVersion4();
        Assert.Null(policy.Review(ProgramId, policy.Revision, firstReview, "accept", "Reviewed",
            Actor(ReviewerId), ReviewerId, Now.AddMinutes(1)));
        Assert.Null(policy.Approve(ProgramId, policy.Revision, Uuid.CreateVersion4(), firstReview,
            new DateOnly(2026, 10, 1), true, "Approved", null, Actor(ApproverId), ApproverId,
            Now.AddMinutes(2)));
        Assert.Null(policy.ProposeSuccessor(ProgramId, 1, Content("Successor"),
            Actor(AuthorId), AuthorId, Now.AddMinutes(3)));
        var successorReview = Uuid.CreateVersion4();
        Assert.Null(policy.Review(ProgramId, policy.Revision, successorReview, "accept",
            "Reviewed", Actor(ReviewerId), ReviewerId, Now.AddMinutes(4)));
        Assert.Null(policy.Approve(ProgramId, policy.Revision, Uuid.CreateVersion4(),
            successorReview, new DateOnly(2027, 1, 1), false, "Approved successor",
            "impact-digest", Actor(ApproverId), ApproverId, Now.AddMinutes(5)));
        Assert.Null(policy.ProposeRetirement(ProgramId, 2, new DateOnly(2027, 6, 1),
            "Policy retired", Actor(AuthorId), AuthorId, Now.AddMinutes(6)));
        var retirementReview = Uuid.CreateVersion4();
        Assert.Null(policy.Review(ProgramId, policy.Revision, retirementReview, "accept",
            "Reviewed", Actor(ReviewerId), ReviewerId, Now.AddMinutes(7)));
        Assert.Null(policy.ApproveRetirement(ProgramId, policy.Revision, Uuid.CreateVersion4(),
            retirementReview, "Approved retirement", Actor(ApproverId), ApproverId,
            Now.AddMinutes(8)));

        // Act
        await source.SeedAsync(policy);
        var events = await source.FactsAsync(TenantId, policy.Id);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(TenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var ev in events)
                await directory.ApplyAsync(ev, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var page = await directory.ListProgramAsync(TenantId, ProgramId, 50, null, TestContext.Current.CancellationToken);
        var replayedPolicy = new AggregateScenario<Policy>(new Policy(TenantId, policy.Id))
            .Given(events.Select((ev, index) => DomainEventSeed.Attach(RoundTrip(ev), policy.Id,
                (ulong)index + 1)).ToArray()).Aggregate;
        var reader = new PolicyReader(new PolicyAggregateReader(replayedPolicy), source.Events, source.Content);
        var versions = await new ListPolicyVersionsHandler(reader).HandleAsync(
            new RequestContext<ListPolicyVersions>(new ListPolicyVersions(TenantId, ProgramId,
                policy.Id), new ClaimsPrincipal()), CancellationToken.None);
        var effective = await new GetEffectivePolicyVersionHandler(reader).HandleAsync(
            new RequestContext<GetEffectivePolicyVersion>(new GetEffectivePolicyVersion(TenantId,
                ProgramId, policy.Id, new DateOnly(2026, 12, 31)), new ClaimsPrincipal()),
            CancellationToken.None);
        var effectiveSuccessor = await new GetEffectivePolicyVersionHandler(reader).HandleAsync(
            new RequestContext<GetEffectivePolicyVersion>(new GetEffectivePolicyVersion(TenantId,
                ProgramId, policy.Id, new DateOnly(2027, 1, 1)), new ClaimsPrincipal()),
            CancellationToken.None);
        var afterRetirement = await new GetEffectivePolicyVersionHandler(reader).HandleAsync(
            new RequestContext<GetEffectivePolicyVersion>(new GetEffectivePolicyVersion(TenantId,
                ProgramId, policy.Id, new DateOnly(2027, 6, 1)), new ClaimsPrincipal()),
            CancellationToken.None);

        // Assert
        var summary = Assert.Single(page.Items);
        Assert.Equal("retired", summary.Status);
        Assert.Null(summary.PendingStatus);
        Assert.Equal(2, summary.CurrentVersion);
        Assert.Null(summary.NextReviewDueOn);
        Assert.True(versions.IsSuccess);
        Assert.Equal(["superseded", "retired"],
            versions.Value.Items.Select(static version => version.Status));
        Assert.True(effective.IsSuccess);
        Assert.Equal(1, effective.Value.Version);
        Assert.True(effectiveSuccessor.IsSuccess);
        Assert.Equal(2, effectiveSuccessor.Value.Version);
        Assert.Equal(RequestErrorKind.NotFound, afterRetirement.Error!.Kind);
    }

    [Fact]
    public async Task ShouldListCampaignsBoundToExactVersionGivenLaunchedAndClosedCampaigns()
    {
        // Arrange
        var directory = new FitzCampaignDirectory(new InMemoryKvClient());
        var policyId = Uuid.CreateVersion4();
        var first = Launched(policyId, 1, Now);
        var second = Launched(policyId, 2, Now.AddDays(1));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         new CheckpointIdentity(FitzCampaignDirectory.ProjectorName,
                             EventStreamPattern.ForPattern(TenantId.ToString(),
                                 "policy-distribution-campaigns")), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(first, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(second, TestContext.Current.CancellationToken);
            await directory.ApplyAsync(CampaignFacts.Closed(TenantId, first.CampaignId,
                new DateOnly(2026, 11, 1), "Done", Actor(AuthorId), Now.AddDays(30)), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }
        var page = await directory.ListProgramAsync(TenantId, ProgramId, 50, null, TestContext.Current.CancellationToken);
        var boundToFirst = await directory.ListForSubjectAsync(TenantId, ProgramId, policyId, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([first.CampaignId, second.CampaignId],
            page.Items.Select(static campaign => campaign.CampaignId));
        Assert.Equal("closed", page.Items[0].Status);
        Assert.Equal("open", page.Items[1].Status);
        Assert.Equal([first.CampaignId], boundToFirst);
    }

    static PolicyCampaignLaunched Launched(Uuid policyId, long version, DateTimeOffset at)
    {
        var campaignId = Uuid.CreateVersion4();
        var stream = new PolicyDistributionCampaign(TenantId, campaignId).Stream;
        return new PolicyCampaignLaunched(TenantId, ProgramId, campaignId,
            new CampaignSubject("policy", policyId, "POL-B", "Policy", version, "sha"),
            PolicyAudience.CoreSecurity, CampaignFacts.Opaque(), Uuid.CreateVersion4(), "roster",
            DateOnly.FromDateTime(at.UtcDateTime), DateOnly.FromDateTime(at.UtcDateTime).AddDays(30),
            null, PolicyDistributionCampaign.DefaultAcknowledgementText, 3, Actor(AuthorId),
            AuthorId, at, CampaignFacts.Provenance(campaignId, "LaunchPolicyCampaign", stream, Actor(AuthorId), at),
            CampaignFacts.Opaque(), CampaignFacts.Opaque());
    }

    static CheckpointIdentity Identity(Uuid tenantId) => new(FitzPolicyDirectory.ProjectorName,
        EventStreamPattern.ForPattern(tenantId.ToString(), "policies"));

    static DomainEvent RoundTrip(DomainEvent ev) => (DomainEvent)JsonSerializer.Deserialize(
        JsonSerializer.Serialize(ev, ev.GetType(), ComplianceCoreJsonMetadata.Default), ev.GetType(),
        ComplianceCoreJsonMetadata.Default)!;

    sealed class PolicyAggregateReader(Policy policy) : IAggregateReader
    {
        public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate,
            CancellationToken ct = default) where TAggregate : Aggregate =>
            ValueTask.FromResult(policy is TAggregate typed ? typed : aggregate);
    }

    sealed class CountingKvClient(IKvClient inner) : IKvClient
    {
        public int ScannedRows { get; set; }

        public async Task<IKvTransaction> BeginAsync(string route,
            KvMode mode = KvMode.ReadWrite, CancellationToken ct = default) =>
            new CountingTransaction(await inner.BeginAsync(route, mode, ct), this);

        public Task<KvSubscription> SubscribeAsync(string pattern, CancellationToken ct = default) =>
            inner.SubscribeAsync(pattern, ct);

        sealed class CountingTransaction(IKvTransaction inner, CountingKvClient owner) : IKvTransaction
        {
            public string Route => inner.Route;
            public Task<KvGetResult> GetAsync(ReadOnlyMemory<byte> key, CancellationToken ct = default) =>
                inner.GetAsync(key, ct);
            public Task PutAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> value,
                CancellationToken ct = default) => inner.PutAsync(key, value, ct);
            public Task InsertAsync(ReadOnlyMemory<byte> key, ReadOnlyMemory<byte> value,
                CancellationToken ct = default) => inner.InsertAsync(key, value, ct);
            public Task DeleteAsync(ReadOnlyMemory<byte> key, CancellationToken ct = default) =>
                inner.DeleteAsync(key, ct);
            public Task DeleteRangeAsync(ReadOnlyMemory<byte> startKey, ReadOnlyMemory<byte> endKey,
                CancellationToken ct = default) => inner.DeleteRangeAsync(startKey, endKey, ct);
            public async Task<KvScanResult> ScanAsync(KvScanQuery query, CancellationToken ct = default)
            {
                var result = await inner.ScanAsync(query, ct);
                owner.ScannedRows += result.Pairs.Count;
                return result;
            }
            public Task CommitAsync(KvDurability durability, CancellationToken ct = default) =>
                inner.CommitAsync(durability, ct);
            public Task RollbackAsync(CancellationToken ct = default) => inner.RollbackAsync(ct);
            public ValueTask DisposeAsync() => inner.DisposeAsync();
        }
    }
}
