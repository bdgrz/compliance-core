using System.Runtime.CompilerServices;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.History;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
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
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Handlers;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftNativeIntegrityTests
{
    [Theory]
    [InlineData("first_owner")]
    [InlineData("affected_owner")]
    [InlineData("expected_owner")]
    [InlineData("command")]
    [InlineData("gate")]
    [InlineData("actor")]
    [InlineData("aggregate")]
    [InlineData("native_payload")]
    public async Task ShouldRollBackBothRiskDraftProjectionsGivenMalformedNativeBinding(string malformed)
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = RiskDraft.IdFor(tenant, program, "R-BOUND");
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, user));
        Assert.True((await new CreateRiskDraftHandler(fixture.Operations()).HandleAsync(RiskDraftSourceFixture.Context(
            new CreateRiskDraft(id, tenant, program, "R-BOUND", "Title", "Scenario", "Effect"), user), CancellationToken.None)).IsSuccess);
        Assert.True((await new ReviseRiskDraftHandler(fixture.Operations()).HandleAsync(RiskDraftSourceFixture.Context(
            new ReviseRiskDraft(Uuid.CreateVersion4(), tenant, program, id, 1, "Revision", "Scenario", "Effect"), user), CancellationToken.None)).IsSuccess);
        var facts = await fixture.FactsAsync(tenant, id);
        var original = Assert.IsType<RiskDraftRevised>(facts[1]);
        var other = new EventStreamAddress(Uuid.CreateVersion4().ToString(), RiskDraft.Area, id.ToString());
        var operation = malformed switch
        {
            "first_owner" => original.Operation with { FirstOwner = other },
            "affected_owner" => original.Operation with { AffectedOwner = other },
            "expected_owner" => original.Operation with { ExpectedRevisionOwner = other },
            "command" => original.Operation with { CommandKind = nameof(CreateRiskDraft) },
            "gate" => original.Operation with { OriginalExpectedRevision = 0 },
            "actor" => original.Operation with { Actor = original.Operation.Actor with { Display = "Another author" } },
            _ => original.Operation,
        };
        var body = (await fixture.Drafts.ReadAsync(tenant, program, id, TestContext.Current.CancellationToken)).Current!;
        var reference = malformed == "native_payload" ? await NativeContent.WriteAsync(fixture.Content, tenant, RiskDraftFactContent.Schema,
            body with { Content = body.Content with { Title = "Forged native payload" } }, TestContext.Current.CancellationToken) : original.Content;
        var invalid = original with { Operation = operation, Content = reference };
        invalid.AttachMetadata(original.Metadata with { AggregateId = malformed == "aggregate" ? Uuid.CreateVersion4() : id });
        var current = new FitzRiskDraftDirectory(new InMemoryKvClient(), fixture.Content, fixture.Drafts);
        var history = new FitzRiskDraftHistoryDirectoryV1(new InMemoryKvClient(), fixture.Content, fixture.Drafts);
        var currentIdentity = Identity(FitzRiskDraftDirectory.ProjectorName, tenant);
        var historyIdentity = Identity(FitzRiskDraftHistoryDirectoryV1.ProjectorName, tenant);

        // Act
        await using (var batch = await current.BeginAsync(new ProjectionBatchContext(currentIdentity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await current.ApplyAsync(facts[0], TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<ImmutableContentIntegrityException>(async () => await current.ApplyAsync(invalid, TestContext.Current.CancellationToken));
        }
        await using (var batch = await history.BeginAsync(new ProjectionBatchContext(historyIdentity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await history.ApplyAsync(facts[0], TestContext.Current.CancellationToken);
            await Assert.ThrowsAsync<ImmutableContentIntegrityException>(async () => await history.ApplyAsync(invalid, TestContext.Current.CancellationToken));
        }

        // Assert
        Assert.Null(await current.GetAsync(tenant, id, TestContext.Current.CancellationToken));
        Assert.Null(await current.GetRevisionAsync(tenant, id, 1, TestContext.Current.CancellationToken));
        Assert.Null(await history.GetRevisionAsync(tenant, id, 1, TestContext.Current.CancellationToken));
        Assert.Equal(ProjectionCheckpoint.Start, await current.LoadCheckpointAsync(currentIdentity, TestContext.Current.CancellationToken));
        Assert.Equal(ProjectionCheckpoint.Start, await history.LoadCheckpointAsync(historyIdentity, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldRejectAlienEarlierRiskDraftRevisionGivenLegitimateFinalOwnerCut()
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var user = Uuid.CreateVersion4();
        var id = RiskDraft.IdFor(tenant, program, "R-LOCAL");
        await fixture.SeedProgramAsync(tenant, program, RbacIds.Member(tenant, user));
        Assert.True((await new CreateRiskDraftHandler(fixture.Operations()).HandleAsync(RiskDraftSourceFixture.Context(
            new CreateRiskDraft(id, tenant, program, "R-LOCAL", "Local", "Scenario", "Effect"), user), CancellationToken.None)).IsSuccess);
        Assert.True((await new ReviseRiskDraftHandler(fixture.Operations()).HandleAsync(RiskDraftSourceFixture.Context(
            new ReviseRiskDraft(Uuid.CreateVersion4(), tenant, program, id, 1, "Final local", "Scenario", "Effect"), user), CancellationToken.None)).IsSuccess);
        var alienTenant = Uuid.CreateVersion4();
        var alienProgram = Uuid.CreateVersion4();
        var alien = new RiskDraftRules(alienTenant, RiskDraft.IdFor(alienTenant, alienProgram, "R-ALIEN"));
        Assert.True(alien.Create(alienProgram, alien.Id, "R-ALIEN", new RiskDraftContent("Alien", "Alien scenario", "Effect", null),
            Uuid.CreateVersion4(), "Alien author", DateTimeOffset.UtcNow).IsSuccess);
        var replacement = Assert.Single(await fixture.PublishAsync(alien));
        var events = new ChangedHistory(fixture.Events, id, replacement);
        var reader = new RiskDraftReader(fixture.Reader, events, fixture.Content);

        // Act
        var failure = await Assert.ThrowsAsync<ImmutableContentIntegrityException>(async () =>
            await reader.ReadRevisionsAsync(tenant, program, id, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("owner", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, (await fixture.Drafts.ReadRevisionsAsync(tenant, program, id, TestContext.Current.CancellationToken)).Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ShouldRejectMalformedNullNarrativeGivenVerifiedRiskDraftBlob(bool missingIdentifier)
    {
        // Arrange
        await using var fixture = new RiskDraftSourceFixture();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var rules = new RiskDraftRules(tenant, RiskDraft.IdFor(tenant, program, "R-NULL"));
        Assert.True(rules.Create(program, rules.Id, "R-NULL", new RiskDraftContent("Title", "Scenario", "Effect", null),
            Uuid.CreateVersion4(), "Author", DateTimeOffset.UtcNow).IsSuccess);
        var original = Assert.IsType<RiskDraftCreated>(Assert.Single(await fixture.PublishAsync(rules)));
        var malformed = missingIdentifier ? rules.Current! with { Identifier = null! } : rules.Current! with { Content = null! };
        var reference = await NativeContent.WriteAsync(fixture.Content, tenant, RiskDraftFactContent.Schema, malformed, TestContext.Current.CancellationToken);
        var invalid = original with { Header = missingIdentifier ? original.Header with { Identifier = null! } : original.Header, Content = reference };

        // Act
        var failure = await Assert.ThrowsAsync<ImmutableContentIntegrityException>(async () =>
            await RiskDraftFactContent.ReadAsync(fixture.Content, invalid, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains("risk draft", failure.Message, StringComparison.OrdinalIgnoreCase);
    }

    static CheckpointIdentity Identity(string projector, Uuid tenant) => new(projector,
        EventStreamPattern.ForPattern(tenant.ToString(), RiskDraft.Area));

    sealed class ChangedHistory(IDomainEventReader inner, Uuid local, DomainEvent replacement) : IDomainEventReader
    {
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamAddress stream, ulong fromOffset,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(stream, fromOffset, ct))
                yield return Change(record);
        }
        public async IAsyncEnumerable<DomainEventRecord> ReadAsync(EventStreamPattern pattern, EventCursor cursor,
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await foreach (var record in inner.ReadAsync(pattern, cursor, ct))
                yield return Change(record);
        }
        DomainEventRecord Change(DomainEventRecord record) => record.Event is RiskDraftCreated { RiskId: var risk } && risk == local
            ? record with { Event = replacement } : record;
    }
}
