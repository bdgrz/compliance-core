using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.History;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftActorProjectionTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid MemberId = Uuid.CreateVersion4();
    static readonly Uuid RiskId = RiskDraft.IdFor(TenantId, ProgramId, "R-01");
    static readonly ActorReference Process =
        ActorReference.ForSystemProcess("reactor:risk-import", "risk-import");

    [Fact]
    public async Task ShouldProjectMemberActorGivenLegacyCreatedEventInDraftDirectory()
    {
        // Arrange
        await using var native = new RiskDraftSourceFixture();
        var directory = new FitzRiskDraftDirectory(new InMemoryKvClient(), native.Content, native.Drafts);
        await ProjectAsync(directory, directory.ApplyAsync, FitzRiskDraftDirectory.ProjectorName, await NativeCreatedAsync(native, LegacyCreated()));

        // Act
        var view = await directory.GetAsync(TenantId, RiskId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ActorReference.ForMember(MemberId, "Legacy display"), view?.LastChangedBy);
    }

    [Fact]
    public async Task ShouldProjectSnapshottedActorGivenSnapshottedCreatedEventInDraftDirectory()
    {
        // Arrange
        await using var native = new RiskDraftSourceFixture();
        var directory = new FitzRiskDraftDirectory(new InMemoryKvClient(), native.Content, native.Drafts);
        await ProjectAsync(directory, directory.ApplyAsync, FitzRiskDraftDirectory.ProjectorName,
            await NativeCreatedAsync(native, LegacyCreated() with { StoredActor = Process }));

        // Act
        var view = await directory.GetAsync(TenantId, RiskId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Process, view?.LastChangedBy);
    }

    [Fact]
    public async Task ShouldProjectMemberActorGivenLegacyCreatedEventInHistoryDirectory()
    {
        // Arrange
        await using var native = new RiskDraftSourceFixture();
        var directory = new FitzRiskDraftHistoryDirectoryV1(new InMemoryKvClient(), native.Content, native.Drafts);
        await ProjectAsync(directory, directory.ApplyAsync, FitzRiskDraftHistoryDirectoryV1.ProjectorName, await NativeCreatedAsync(native, LegacyCreated()));

        // Act
        var view = await directory.GetRevisionAsync(TenantId, RiskId, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ActorReference.ForMember(MemberId, "Legacy display"), view?.Actor);
    }

    [Fact]
    public async Task ShouldProjectSnapshottedActorGivenSnapshottedCreatedEventInHistoryDirectory()
    {
        // Arrange
        await using var native = new RiskDraftSourceFixture();
        var directory = new FitzRiskDraftHistoryDirectoryV1(new InMemoryKvClient(), native.Content, native.Drafts);
        await ProjectAsync(directory, directory.ApplyAsync, FitzRiskDraftHistoryDirectoryV1.ProjectorName,
            await NativeCreatedAsync(native, LegacyCreated() with { StoredActor = Process }));

        // Act
        var view = await directory.GetRevisionAsync(TenantId, RiskId, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Process, view?.Actor);
    }

    static async Task<DomainEvent> NativeCreatedAsync(RiskDraftSourceFixture native, RiskDraftCreatedContent created)
    {
        var rules = new RiskDraftRules(created.TenantId, created.RiskId);
        rules.Apply(created);
        await RiskDraftSeeds.WriteAsync(native.Writer, native.Content, rules);
        return Assert.Single(await native.FactsAsync(created.TenantId, created.RiskId));
    }

    static RiskDraftCreatedContent LegacyCreated() => Assert.IsType<RiskDraftCreatedContent>(
        JsonSerializer.Deserialize($$"""
            {"tenant_id":"{{TenantId}}","program_id":"{{ProgramId}}","risk_id":"{{RiskId}}","create_request_id":"{{Uuid.CreateVersion4()}}","identifier":"R-01","content":{"title":"Provider outage","scenario":"Provider unavailable","potential_effect":"Requests cannot be processed","source_note":"Management note"},"actor_member_id":"{{MemberId}}","actor_display":"Legacy display","changed_at":"2026-09-23T12:00:00+00:00"}
            """, ComplianceCoreJsonContext.Default.RiskDraftCreatedContent));

    static async Task ProjectAsync(IProjectionStore store,
        Func<DomainEvent, CancellationToken, ValueTask> apply, string name,
        DomainEvent domainEvent)
    {
        await using var batch = await store.BeginAsync(new ProjectionBatchContext(
            new CheckpointIdentity(name, EventStreamPattern.ForPattern(TenantId.ToString(),
                "risks")), ProjectionCheckpoint.Start));
        await apply(domainEvent, CancellationToken.None);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
