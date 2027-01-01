using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Controls.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Events;
using Badger.Features.Controls.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Responsibilities.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Controls.Tests;

public sealed class FitzControlDraftDirectoryV2Tests
{
    [Fact]
    public async Task ShouldUseIndependentV2CheckpointGivenCurrentControlDraftProjection()
    {
        // Arrange
        await using var source = new ControlProjectionScenario();
        var directory = new FitzControlDraftDirectoryV2(source.Kv, source.Controls);
        var tenantId = Uuid.CreateVersion4();
        var checkpoint = new ProjectionCheckpoint(new EventCursor("control-draft-v3"));
        await source.PublishAsync(Created(tenantId, Uuid.CreateVersion4(), "AC-V2",
            new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero)));

        // Act
        await source.ProjectAsync(directory, directory.ApplyAsync, FitzControlDraftDirectoryV2.ProjectorName,
            tenantId, checkpoint: checkpoint);

        // Assert
        Assert.Equal(checkpoint, await directory.LoadCheckpointAsync(tenantId, TestContext.Current.CancellationToken));
        Assert.Equal(ProjectionCheckpoint.Start, await new LegacyCheckpointRepository(source.Kv).LoadCheckpointAsync(new CheckpointIdentity(
            "ControlDraftDirectoryV2", EventStreamPattern.ForPattern(tenantId.ToString(), ControlDraft.Area)), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldPageProgramDraftsWithoutDisclosingOtherProgramsOrTenantsGivenSharedDirectory()
    {
        // Arrange
        await using var source = new ControlProjectionScenario();
        var directory = new FitzControlDraftDirectoryV2(source.Kv, source.Controls);
        var tenantId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var otherProgramId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);
        var expected = Enumerable.Range(1, 201).Select(index => $"AC-{index:D3}").ToArray();
        var otherControlId = ControlDraft.IdFor(tenantId, otherProgramId, "OTHER");
        foreach (var identifier in expected)
            await source.PublishAsync(Created(tenantId, programId, identifier, now));
        await source.PublishAsync(Created(tenantId, otherProgramId, "OTHER", now));
        await source.ProjectAsync(directory, directory.ApplyAsync, FitzControlDraftDirectoryV2.ProjectorName, tenantId);

        // Act
        var first = await directory.ListProgramAsync(tenantId, programId, 200, null, TestContext.Current.CancellationToken);
        var second = await directory.ListProgramAsync(tenantId, programId, 200, first.NextCursor, TestContext.Current.CancellationToken);
        var otherProgram = await directory.ListProgramAsync(tenantId, otherProgramId, 200, null, TestContext.Current.CancellationToken);
        var alienProgram = await directory.ListProgramAsync(otherTenantId, programId, 200, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(200, first.Items.Length);
        Assert.Single(second.Items);
        Assert.Equal(expected, first.Items.Concat(second.Items).Select(item => item.Identifier));
        Assert.Equal("OTHER", Assert.Single(otherProgram.Items).Identifier);
        Assert.Empty(alienProgram.Items);
        Assert.Null(await directory.GetAsync(otherTenantId, otherControlId, TestContext.Current.CancellationToken));
        Assert.Null(await directory.GetRevisionAsync(otherTenantId, otherControlId, 1, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldPreserveRevisionHistoryAndAttributionGivenCommittedProjection()
    {
        // Arrange
        await using var source = new ControlProjectionScenario();
        var directory = new FitzControlDraftDirectoryV2(source.Kv, source.Controls);
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);
        var rules = Created(tenantId, programId, "AC-01", now);
        var created = Assert.IsType<ControlDraftCreated>(Assert.Single(await source.PublishAsync(rules)));
        var nextActorId = Uuid.CreateVersion4();
        Assert.Null(rules.Revise(programId, 1, Content() with { Title = "Revised" }, nextActorId,
            "Reviewer", now.AddMinutes(1)));
        await source.PublishAsync(rules);
        await source.ProjectAsync(directory, directory.ApplyAsync, FitzControlDraftDirectoryV2.ProjectorName, tenantId);

        // Act
        var current = await directory.GetAsync(tenantId, created.ControlId, TestContext.Current.CancellationToken);
        var first = await directory.GetRevisionAsync(tenantId, created.ControlId, 1, TestContext.Current.CancellationToken);
        var second = await directory.GetRevisionAsync(tenantId, created.ControlId, 2, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, current?.Revision);
        Assert.Equal("draft", current?.Status);
        Assert.Equal("unresolved", current?.OwnerResolution);
        Assert.Equal("unresolved", current?.ApplicabilityResolution);
        Assert.Equal("Revised", current?.Content.Title);
        Assert.Equal(nextActorId, current?.LastChangedByMemberId);
        Assert.Equal(created.ActorMemberId, first?.ChangedByMemberId);
        Assert.Equal("Access review", first?.Content.Title);
        Assert.Equal(nextActorId, second?.ChangedByMemberId);
        Assert.Equal("Revised", second?.Content.Title);
    }

    [Fact]
    public async Task ShouldRollBackDraftAndCheckpointGivenInvalidProjectionRevision()
    {
        // Arrange
        await using var source = new ControlProjectionScenario();
        var directory = new FitzControlDraftDirectoryV2(source.Kv, source.Controls);
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var identity = Checkpoint(tenantId);
        var now = new DateTimeOffset(2026, 9, 20, 12, 0, 0, TimeSpan.Zero);
        var rules = Created(tenantId, programId, "AC-01", now);
        var created = Assert.IsType<ControlDraftCreated>(Assert.Single(await source.PublishAsync(rules)));
        var malformed = new ControlProjectionFacts();
        var invalid = await malformed.FreezeAsync(new ControlDraftRevisedContent(tenantId, programId,
            created.ControlId, 3, Content(), created.ActorMemberId, "Author", now.AddMinutes(1)));

        // Act
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await directory.ApplyAsync(created, TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<InvalidOperationException>(async () => await directory.ApplyAsync(invalid, TestContext.Current.CancellationToken));
        }
        var missing = await directory.GetAsync(tenantId, created.ControlId, TestContext.Current.CancellationToken);
        var missingRevision = await directory.GetRevisionAsync(tenantId, created.ControlId, 1, TestContext.Current.CancellationToken);
        var checkpoint = await directory.LoadCheckpointAsync(identity, TestContext.Current.CancellationToken);
        await source.ProjectAsync(directory, directory.ApplyAsync, FitzControlDraftDirectoryV2.ProjectorName,
            tenantId, [created]);

        // Assert
        Assert.Null(missing);
        Assert.Null(missingRevision);
        Assert.Equal(ProjectionCheckpoint.Start, checkpoint);
        Assert.Equal(1, (await directory.GetAsync(tenantId, created.ControlId, TestContext.Current.CancellationToken))?.Revision);
    }

    [Fact]
    public async Task ShouldRemoveCurrentDraftGivenDiscardOfUnpublishedControl()
    {
        // Arrange
        await using var source = new ControlProjectionScenario();
        var directory = new FitzControlDraftDirectoryV2(source.Kv, source.Controls);
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero);
        var rules = Created(tenantId, programId, "AC-06", now);
        await source.PublishAsync(rules);
        Assert.Null(rules.Discard(programId, 1, "Not needed", Uuid.CreateVersion4(), "Author", now.AddMinutes(1)));
        await source.PublishAsync(rules);

        // Act
        await source.ProjectAsync(directory, directory.ApplyAsync, FitzControlDraftDirectoryV2.ProjectorName, tenantId);

        // Assert
        Assert.Null(await directory.GetAsync(tenantId, rules.Id, TestContext.Current.CancellationToken));
        Assert.Empty((await directory.ListProgramAsync(tenantId, programId, 20, null, TestContext.Current.CancellationToken)).Items);
    }

    [Fact]
    public async Task ShouldExposeSuccessorVersionIdGivenProjectedSuccessorProposal()
    {
        // Arrange
        await using var source = new ControlProjectionScenario();
        var directory = new FitzControlDraftDirectoryV2(source.Kv, source.Controls);
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 9, 22, 12, 0, 0, TimeSpan.Zero);
        var rules = Created(tenantId, programId, "AC-07", now);
        var owner = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        var review = Uuid.CreateVersion4();
        Assert.Null(rules.AssignResponsibility(new ResponsibilityScope("control", rules.Id, rules.DraftVersionId, 1),
            Uuid.CreateVersion4(), owner, ResponsibilityType.ControlOwner, Uuid.CreateVersion4(), "Manager", now,
            now.AddMinutes(-1), null, []));
        Assert.Null(rules.Review(programId, 1, review, "accept", "Reviewed", reviewer, "Reviewer", now.AddMinutes(1)));
        Assert.Null(rules.Approve(programId, 1, Uuid.CreateVersion4(), review, DateOnly.FromDateTime(now.UtcDateTime),
            "Approved", new HashSet<Uuid> { owner }, approver, "Approver", now.AddMinutes(2)));
        await source.PublishAsync(rules);
        var successorId = ControlVersionIds.Sequence(rules.Id, 2);
        Assert.Null(rules.ProposeSuccessor(programId, rules.ApprovedVersion!.VersionId,
            Content() with { Title = "Successor" }, Uuid.CreateVersion4(), "Author", now.AddDays(1)));
        await source.PublishAsync(rules);

        // Act
        await source.ProjectAsync(directory, directory.ApplyAsync, FitzControlDraftDirectoryV2.ProjectorName, tenantId);

        // Assert
        var draft = Assert.IsType<ControlDraftView>(await directory.GetAsync(tenantId, rules.Id, TestContext.Current.CancellationToken));
        Assert.Equal(successorId, draft.DraftVersionId);
        Assert.Equal(2, draft.Revision);
        Assert.Equal("Successor", draft.Content.Title);
    }

    static CheckpointIdentity Checkpoint(Uuid tenantId) => new(FitzControlDraftDirectoryV2.ProjectorName,
        EventStreamPattern.ForPattern(tenantId.ToString(), ControlDraft.Area));

    static ControlRules Created(Uuid tenantId, Uuid programId, string identifier, DateTimeOffset now)
    {
        var rules = new ControlRules(tenantId, ControlDraft.IdFor(tenantId, programId, identifier));
        Assert.True(rules.Create(programId, Uuid.CreateVersion4(), identifier, Content(), Uuid.CreateVersion4(),
            "Author", now).IsSuccess);
        return rules;
    }

    sealed class LegacyCheckpointRepository(Cntryl.Fitz.IKvClient client)
        : FitzKvProjectionStore(client, "kv://bdgrz/control-draft-directory-v2/projection", "ControlDraftDirectoryV2");

    static ControlDraftContent Content() => new("Access review", "Review access",
        "Management reviews access", "The owner reviews the access list quarterly.", ["Dated review record"]);
}
