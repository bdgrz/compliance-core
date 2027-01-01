using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.Commitments.History;
using Badger.Features.Commitments.Readers;
using Badger.Features.Commitments.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Commands;
using Badger.Features.Commitments.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Commitments.Tests;

public sealed class CommitmentDraftActorProjectionTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid MemberId = Uuid.CreateVersion4();
    static readonly Uuid DraftId = CommitmentDraft.IdFor(TenantId, ProgramId, "service_commitment", "SC-01");
    static readonly ActorReference Process =
        ActorReference.ForSystemProcess("reactor:commitment-import", "commitment-import");

    [Fact]
    public async Task ShouldProjectMemberActorGivenLegacyCreatedEventInDraftDirectory()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var directory = new FitzCommitmentDraftDirectory(native.Kv, native.Commitments);
        await ProjectAsync(native, directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName, LegacyCreated());

        // Act
        var view = await directory.GetAsync(TenantId, DraftId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ActorReference.ForMember(MemberId, "Legacy display"), view?.LastChangedBy);
    }

    [Fact]
    public async Task ShouldProjectSnapshottedActorGivenSnapshottedCreatedEventInDraftDirectory()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var directory = new FitzCommitmentDraftDirectory(native.Kv, native.Commitments);
        await ProjectAsync(native, directory, directory.ApplyAsync, FitzCommitmentDraftDirectory.ProjectorName,
            LegacyCreated() with { StoredActor = Process });

        // Act
        var view = await directory.GetAsync(TenantId, DraftId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Process, view?.LastChangedBy);
    }

    [Fact]
    public async Task ShouldProjectMemberActorGivenLegacyCreatedEventInHistoryDirectory()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var directory = new FitzCommitmentDraftHistoryDirectoryV1(native.Kv, native.Commitments);
        await ProjectAsync(native, directory, directory.ApplyAsync, FitzCommitmentDraftHistoryDirectoryV1.ProjectorName, LegacyCreated());

        // Act
        var view = await directory.GetRevisionAsync(TenantId, DraftId, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ActorReference.ForMember(MemberId, "Legacy display"), view?.Actor);
    }

    [Fact]
    public async Task ShouldProjectSnapshottedActorGivenSnapshottedCreatedEventInHistoryDirectory()
    {
        // Arrange
        await using var native = new CommitmentProjectionScenario();
        var directory = new FitzCommitmentDraftHistoryDirectoryV1(native.Kv, native.Commitments);
        await ProjectAsync(native, directory, directory.ApplyAsync, FitzCommitmentDraftHistoryDirectoryV1.ProjectorName,
            LegacyCreated() with { StoredActor = Process });

        // Act
        var view = await directory.GetRevisionAsync(TenantId, DraftId, 1, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Process, view?.Actor);
    }

    static CommitmentDraftCreatedContent LegacyCreated() => Assert.IsType<CommitmentDraftCreatedContent>(
        JsonSerializer.Deserialize($$"""
            {"tenant_id":"{{TenantId}}","program_id":"{{ProgramId}}","draft_id":"{{DraftId}}","create_request_id":"{{Uuid.CreateVersion4()}}","service_id":"{{Uuid.CreateVersion4()}}","kind":"service_commitment","identifier":"SC-01","statement":"First statement","context":"Draft context","source_reference":"Source A","actor_member_id":"{{MemberId}}","actor_display":"Legacy display","changed_at":"2026-09-23T12:00:00+00:00"}
            """, ComplianceCoreJsonContext.Default.CommitmentDraftCreatedContent));

    static async Task ProjectAsync(CommitmentProjectionScenario native, IProjectionStore store,
        Func<DomainEvent, CancellationToken, ValueTask> apply, string name, CommitmentDraftCreatedContent change)
    {
        var rules = new CommitmentRules(TenantId, DraftId);
        rules.Apply(change);
        var fact = await native.PublishExplicitAsync(rules, change, nameof(CreateCommitmentDraft), DraftId,
            change.ActorMemberId, change.ActorDisplay, change.ChangedAt);
        await native.ProjectAsync(store, apply, name, TenantId, [fact]);
    }
}
