using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using System.Globalization;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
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
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Projectors;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Applications.Tests;

public sealed class ApplicationIncomingRelationshipDirectoryTests
{
    [Fact]
    public async Task ShouldProjectIncomingRelationshipLifecycleAndOrderActiveRowsGivenRelationshipEvents()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var targetId = Uuid.CreateVersion4();
        var firstSourceId = Uuid.CreateVersion4();
        var secondSourceId = Uuid.CreateVersion4();
        var removedSourceId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var approverId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var directory = new FitzApplicationIncomingRelationshipDirectory(new InMemoryKvClient());
        var dependsOn = Recorded(tenantId, firstSourceId, targetId, "depends_on", "active",
            actorId, "Author", now);
        var proposedReplaces = Recorded(tenantId, secondSourceId, targetId, "replaces",
            "proposed", actorId, "Author", now.AddMinutes(1));
        var approvedReplaces = new ApplicationRelationshipApproved(tenantId,
            proposedReplaces.RelationshipId, secondSourceId, targetId, 2, 2, 3,
            new string('a', 64), approverId, "Approver", now.AddMinutes(2));
        var removed = new ApplicationRelationshipGovernedRemoved(tenantId,
            RelationshipId(removedSourceId, "depends_on", targetId), removedSourceId,
            targetId, "depends_on", 2, "No longer required", actorId, "Remover",
            now.AddMinutes(3));
        var removedRecord = Recorded(tenantId, removedSourceId, targetId, "depends_on",
            "active", actorId, "Author", now.AddMinutes(2));
        var sameSourceReplaces = Recorded(tenantId, firstSourceId, targetId, "replaces",
            "proposed", actorId, "Author", now.AddMinutes(4));

        // Act
        await ApplyAsync(directory, tenantId, dependsOn, dependsOn, sameSourceReplaces,
            proposedReplaces, approvedReplaces, approvedReplaces, removedRecord, removed,
            removed);
        var incoming = await directory.ListActiveIncomingAsync(tenantId, targetId, 50, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(3, incoming.Items.Length);
        Assert.DoesNotContain(incoming.Items,
            relationship => relationship.SourceApplicationId == removedSourceId);
        Assert.Equal(incoming.Items.OrderBy(static relationship =>
                relationship.SourceApplicationId.ToString(), StringComparer.Ordinal)
            .ThenBy(static relationship => relationship.RelationshipId.ToString(),
                StringComparer.Ordinal).Select(static relationship => relationship.RelationshipId),
            incoming.Items.Select(static relationship => relationship.RelationshipId));
        Assert.Equal("active", Assert.Single(incoming.Items, relationship =>
            relationship.RelationshipId == dependsOn.RelationshipId).Status);
        Assert.Equal("approved", Assert.Single(incoming.Items, relationship =>
            relationship.RelationshipId == proposedReplaces.RelationshipId).Status);
        Assert.Equal(approverId, Assert.Single(incoming.Items, relationship =>
            relationship.RelationshipId == proposedReplaces.RelationshipId).ActorMemberId);
        Assert.Equal("proposed", Assert.Single(incoming.Items, relationship =>
            relationship.RelationshipId == sameSourceReplaces.RelationshipId).Status);
    }

    [Fact]
    public async Task ShouldIsolateIncomingRelationshipsByTenantGivenSameRelationshipId()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var otherTenantId = Uuid.CreateVersion4();
        var sourceId = Uuid.CreateVersion4();
        var targetId = Uuid.CreateVersion4();
        var directory = new FitzApplicationIncomingRelationshipDirectory(new InMemoryKvClient());
        var first = Recorded(tenantId, sourceId, targetId, "depends_on", "active",
            Uuid.CreateVersion4(), "First tenant", DateTimeOffset.UtcNow);
        var second = first with
        {
            TenantId = otherTenantId,
            ActorMemberId = Uuid.CreateVersion4(),
            ActorDisplay = "Other tenant",
        };

        // Act
        await ApplyAsync(directory, tenantId, first);
        var beforeOtherTenantProjection = await directory.ListActiveIncomingAsync(
            otherTenantId, targetId, 20, null, TestContext.Current.CancellationToken);
        await ApplyAsync(directory, otherTenantId, second);
        var firstTenantRows = await directory.ListActiveIncomingAsync(tenantId, targetId,
            20, null, TestContext.Current.CancellationToken);
        var otherTenantRows = await directory.ListActiveIncomingAsync(otherTenantId,
            targetId, 20, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(beforeOtherTenantProjection.Items);
        Assert.Equal(first.ActorMemberId,
            Assert.Single(firstTenantRows.Items).ActorMemberId);
        Assert.Equal(second.ActorMemberId,
            Assert.Single(otherTenantRows.Items).ActorMemberId);
    }

    [Fact]
    public async Task ShouldReturnOnlyFirstTwoHundredRowsGivenLargerRequestedLimit()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var targetId = Uuid.CreateVersion4();
        var namespaceId = Uuid.CreateVersion4();
        var actorId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var directory = new FitzApplicationIncomingRelationshipDirectory(new InMemoryKvClient());
        var sourceIds = Enumerable.Range(0, 205)
            .Select(index => Uuid.CreateVersion5(namespaceId,
                index.ToString(CultureInfo.InvariantCulture)))
            .OrderBy(static id => id.ToString(), StringComparer.Ordinal).ToArray();
        var events = sourceIds.Select((sourceId, index) => (DomainEvent)Recorded(tenantId,
            sourceId, targetId, "depends_on", "active", actorId, "Author",
            now.AddTicks(index))).ToArray();

        // Act
        await ApplyAsync(directory, tenantId, events);
        var incoming = await directory.ListActiveIncomingAsync(tenantId, targetId, 10_000, null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(200, incoming.Items.Length);
        Assert.Equal(sourceIds.Take(200), incoming.Items.Select(static relationship =>
            relationship.SourceApplicationId));
    }

    [Fact]
    public async Task ShouldRejectMismatchedRelationshipTargetGivenRecordedEvent()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var sourceId = Uuid.CreateVersion4();
        var targetId = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        var valid = Recorded(tenantId, sourceId, targetId, "depends_on", "active",
            Uuid.CreateVersion4(), "Author", now);
        var invalid = valid with { TargetApplicationId = Uuid.CreateVersion4() };
        var directory = new FitzApplicationIncomingRelationshipDirectory(new InMemoryKvClient());

        // Act
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await directory.ApplyAsync(invalid, TestContext.Current.CancellationToken));
    }

    static async Task ApplyAsync(FitzApplicationIncomingRelationshipDirectory directory,
        Uuid tenantId, params DomainEvent[] domainEvents)
    {
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            Identity(tenantId), ProjectionCheckpoint.Start));
        foreach (var domainEvent in domainEvents)
            await directory.ApplyAsync(domainEvent);
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }

    static CheckpointIdentity Identity(Uuid tenantId) => new(
        ApplicationIncomingRelationshipProjector.ProjectorName,
        EventStreamPattern.ForPattern(tenantId.ToString(), "applications"));

    static ApplicationRelationshipRecorded Recorded(Uuid tenantId, Uuid sourceId,
        Uuid targetId, string relationshipType, string status, Uuid actorId,
        string actorDisplay, DateTimeOffset changedAt) => new(tenantId,
        RelationshipId(sourceId, relationshipType, targetId), sourceId, targetId,
        relationshipType, 1, status,
        relationshipType == "replaces" ? 2 : 1,
        relationshipType == "replaces" ? 3 : 1,
        actorId, actorDisplay, changedAt);

    static Uuid RelationshipId(Uuid sourceId, string relationshipType,
        Uuid targetId) => Uuid.CreateVersion5(sourceId,
        $"application-relationship:{relationshipType}:{targetId}");
}
