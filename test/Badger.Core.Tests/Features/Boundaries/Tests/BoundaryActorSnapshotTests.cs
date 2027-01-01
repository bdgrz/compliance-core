using System.Text.Json;
using System.Text.Json.Nodes;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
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
using Badger.Features.Boundaries.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Boundaries.Tests;

public sealed class BoundaryActorSnapshotTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid BoundaryId = Uuid.CreateVersion4();
    static readonly Uuid DecisionId = Uuid.CreateVersion4();
    static readonly Uuid MemberId = Uuid.CreateVersion4();

    [Fact]
    public void ShouldRoundTripReviewActorAndReadLegacyEventGivenMissingSnapshot()
    {
        // Arrange
        var legacyEventJson = $$"""
            {"tenant_id":"{{TenantId}}","boundary_id":"{{BoundaryId}}","draft_version_id":"{{Uuid.CreateVersion4()}}","revision":1,"decision_id":"{{DecisionId}}","outcome":"accept","actor_member_id":"{{MemberId}}","actor_display":"Reviewer at decision time","rationale":"Reviewed","decided_at":"2026-09-27T12:00:00+00:00"}
            """;
        var legacyEvent = Assert.IsType<BoundaryReviewedContent>(JsonSerializer.Deserialize(
            legacyEventJson, ComplianceCoreJsonContext.Default.BoundaryReviewedContent));
        var capturedActor = ActorReference.ForMember(MemberId, "Reviewer at decision time");
        var currentEvent = legacyEvent with { StoredActor = capturedActor };

        // Act
        var eventJson = JsonNode.Parse(JsonSerializer.Serialize(currentEvent,
            ComplianceCoreJsonContext.Default.BoundaryReviewedContent))!;

        // Assert
        Assert.Null(legacyEvent.StoredActor);
        Assert.Equal(capturedActor, legacyEvent.Actor);
        Assert.Equal("member", (string?)eventJson["actor"]?["kind"]);
        Assert.Equal(MemberId.ToString(), (string?)eventJson["actor"]?["id"]);
        Assert.Equal("Reviewer at decision time", (string?)eventJson["actor"]?["display"]);
    }

    [Fact]
    public void ShouldRoundTripDiscardActorAndReadLegacyEventGivenMissingSnapshot()
    {
        // Arrange
        var legacyEventJson = $$"""
            {"tenant_id":"{{TenantId}}","boundary_id":"{{BoundaryId}}","draft_version_id":"{{Uuid.CreateVersion4()}}","revision":1,"actor_member_id":"{{MemberId}}","actor_display":"Discarder at discard time","rationale":"Withdrawn","discarded_at":"2026-09-27T12:00:00+00:00"}
            """;
        var legacyEvent = Assert.IsType<BoundaryDraftDiscardedContent>(JsonSerializer.Deserialize(
            legacyEventJson, ComplianceCoreJsonContext.Default.BoundaryDraftDiscardedContent));
        var capturedActor = ActorReference.ForMember(MemberId, "Discarder at discard time");
        var currentEvent = legacyEvent with { StoredActor = capturedActor };

        // Act
        var eventJson = JsonNode.Parse(JsonSerializer.Serialize(currentEvent,
            ComplianceCoreJsonContext.Default.BoundaryDraftDiscardedContent))!;

        // Assert
        Assert.Null(legacyEvent.StoredActor);
        Assert.Equal(capturedActor, legacyEvent.Actor);
        Assert.Equal("member", (string?)eventJson["actor"]?["kind"]);
        Assert.Equal(MemberId.ToString(), (string?)eventJson["actor"]?["id"]);
        Assert.Equal("Discarder at discard time", (string?)eventJson["actor"]?["display"]);
    }

    [Fact]
    public void ShouldSerializeDecisionActorAndReadLegacyRowsGivenMissingSnapshot()
    {
        // Arrange
        var legacyDecisionJson = $$"""
            {"tenant_id":"{{TenantId}}","boundary_id":"{{BoundaryId}}","decision_id":"{{DecisionId}}","version_id":"{{Uuid.CreateVersion4()}}","revision":1,"outcome":"accept","actor_member_id":"{{MemberId}}","actor_display":"Reviewer at decision time","rationale":"Reviewed","decided_at":"2026-09-27T12:00:00+00:00","supersedes_decision_id":null,"relies_on_decision_id":null,"impact_digest":null}
            """;
        var legacyDecision = Assert.IsType<BoundaryDecisionView>(JsonSerializer.Deserialize(
            legacyDecisionJson,
            ComplianceCoreJsonContext.Default.BoundaryDecisionView));
        var currentDecision = legacyDecision with
        {
            Actor = ActorReference.ForMember(MemberId, "Reviewer at decision time"),
            SeparationOfDutiesWaiverId = Uuid.CreateVersion4(),
        };

        // Act
        var legacyJson = JsonNode.Parse(JsonSerializer.Serialize(legacyDecision,
            ComplianceCoreJsonContext.Default.BoundaryDecisionView))!;
        var currentJson = JsonNode.Parse(JsonSerializer.Serialize(currentDecision,
            ComplianceCoreJsonContext.Default.BoundaryDecisionView))!;

        // Assert
        AssertActor(legacyJson["actor"]);
        AssertActor(currentJson["actor"]);
        Assert.False((bool)legacyJson["separation_of_duties_waived"]!);
        Assert.True((bool)currentJson["separation_of_duties_waived"]!);
    }

    static void AssertActor(JsonNode? actor)
    {
        Assert.Equal("member", (string?)actor?["kind"]);
        Assert.Equal(MemberId.ToString(), (string?)actor?["id"]);
        Assert.Equal("Reviewer at decision time", (string?)actor?["display"]);
    }
}
