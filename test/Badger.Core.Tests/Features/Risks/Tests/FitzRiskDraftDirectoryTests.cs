using Badger.Tests.Testing;
using Cntryl.Portia.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class FitzRiskDraftDirectoryTests
{
    [Fact]
    public async Task ShouldKeepTenantAndProgramPagesSeparateGivenSharedProjection()
    {
        // Arrange
        await using var native = new RiskDraftSourceFixture();
        var directory = new FitzRiskDraftDirectory(new InMemoryKvClient(), native.Content, native.Drafts);
        var tenantId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var otherProgramId = Uuid.CreateVersion4();
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var index in Enumerable.Range(1, 201))
                await directory.ApplyAsync(await CreatedAsync(native, tenantId, programId, $"R-{index:D3}"), TestContext.Current.CancellationToken);
            await directory.ApplyAsync(await CreatedAsync(native, tenantId, otherProgramId, "OTHER"), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var first = await directory.ListProgramAsync(tenantId, programId, 200, null, TestContext.Current.CancellationToken);
        var second = await directory.ListProgramAsync(tenantId, programId, 200,
            first.NextCursor, TestContext.Current.CancellationToken);
        var alien = await directory.ListProgramAsync(otherTenantId, programId, 200, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(200, first.Items.Length);
        Assert.Single(second.Items);
        Assert.Empty(alien.Items);
        Assert.All(first.Items.Concat(second.Items),
            item => Assert.Equal("draft_unassessed", item.Status));
    }

    [Fact]
    public async Task ShouldRollBackCurrentAndHistoryGivenInvalidRevision()
    {
        // Arrange
        await using var native = new RiskDraftSourceFixture();
        var directory = new FitzRiskDraftDirectory(new InMemoryKvClient(), native.Content, native.Drafts);
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var created = await CreatedAsync(native, tenantId, programId, "R-01");
        var rules = (await native.Drafts.ReadAsync(tenantId, programId, created.RiskId, TestContext.Current.CancellationToken)).Rules;
        var change = new RiskDraftRevisedContent(tenantId, programId, created.RiskId, 3,
            new RiskDraftContent("Provider outage", "Changed", "Service outage", "Management observation"),
            created.ActorMemberId, "Editor", created.ChangedAt.AddMinutes(1));
        rules.Apply(change);
        var invalid = DomainEventSeed.Attach(await RiskDraftSeeds.FreezeAsync(native.Content, rules, change, 3), created.RiskId, 3);

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(created, TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () =>
                await directory.ApplyAsync(invalid, TestContext.Current.CancellationToken));
        }
        var current = await directory.GetAsync(tenantId, created.RiskId, TestContext.Current.CancellationToken);
        var history = await directory.GetRevisionAsync(tenantId, created.RiskId, 1, TestContext.Current.CancellationToken);
        var checkpoint = await directory.LoadCheckpointAsync(Identity(tenantId), TestContext.Current.CancellationToken);
        await using (var retry = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(created, TestContext.Current.CancellationToken);
            await retry.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.Null(current);
        Assert.Null(history);
        Assert.Equal(ProjectionCheckpoint.Start, checkpoint);
        Assert.Equal(1, (await directory.GetAsync(tenantId, created.RiskId, TestContext.Current.CancellationToken))?.Revision);
    }

    static CheckpointIdentity Identity(Uuid tenantId) => new(FitzRiskDraftDirectory.ProjectorName,
        EventStreamPattern.ForPattern(tenantId.ToString(), RiskDraft.Area));

    static async Task<RiskDraftCreated> CreatedAsync(RiskDraftSourceFixture native, Uuid tenantId, Uuid programId, string identifier)
    {
        var rules = new RiskDraftRules(tenantId, RiskDraft.IdFor(tenantId, programId, identifier));
        Assert.True(rules.Create(programId, rules.Id, identifier, new RiskDraftContent("Provider outage", "Provider unavailable",
            "Service outage", "Management observation"), Uuid.CreateVersion4(), "Author",
            new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero)).IsSuccess);
        return Assert.IsType<RiskDraftCreated>(Assert.Single(await native.PublishAsync(rules)));
    }
}
