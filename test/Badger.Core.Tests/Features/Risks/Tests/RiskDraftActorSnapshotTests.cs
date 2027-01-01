using System.Text.Json;
using Badger.Tests.Testing;
using System.Text.Json.Nodes;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Readers;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Risks.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskDraftActorSnapshotTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid MemberId = Uuid.CreateVersion4();
    static readonly DateTimeOffset At = new(2026, 9, 23, 12, 0, 0, TimeSpan.Zero);
    static readonly string ContentJson = """{"title":"Provider outage","scenario":"Provider unavailable","potential_effect":"Requests cannot be processed","source_note":"Management note"}""";

    [Fact]
    public async Task ShouldSnapshotEachActorDisplayGivenDisplayChangesBetweenEvents()
    {
        // Arrange
        var riskId = RiskDraft.IdFor(TenantId, ProgramId, "R-01");
        await using var native = new RiskDraftSourceFixture();
        var risk = new RiskDraftRules(TenantId, riskId);
        Assert.True(risk.Create(ProgramId, Uuid.CreateVersion4(), "R-01", Content(),
            MemberId, "First display", At).IsSuccess);
        Assert.Null(risk.Revise(ProgramId, 1, Content() with { Scenario = "Extended outage" },
            MemberId, "Second display", At.AddMinutes(1)));

        // Act
        await RiskDraftSeeds.WriteAsync(native.Writer, native.Content, risk);
        var events = await native.FactsAsync(TenantId, riskId);

        // Assert
        Assert.Equal(ActorReference.ForMember(MemberId, "First display"),
            Assert.IsType<RiskDraftCreated>(events[0]).StoredActor);
        Assert.Equal(ActorReference.ForMember(MemberId, "Second display"),
            Assert.IsType<RiskDraftRevised>(events[1]).StoredActor);
    }

    [Fact]
    public async Task ShouldReplayLegacyEventsWithMemberActorGivenEventsWithoutActor()
    {
        // Arrange
        var riskId = RiskDraft.IdFor(TenantId, ProgramId, "R-01");
        var created = Deserialize<RiskDraftCreatedContent>($$"""
            {"tenant_id":"{{TenantId}}","program_id":"{{ProgramId}}","risk_id":"{{riskId}}","create_request_id":"{{Uuid.CreateVersion4()}}","identifier":"R-01","content":{{ContentJson}},"actor_member_id":"{{MemberId}}","actor_display":"First display","changed_at":"2026-09-23T12:00:00+00:00"}
            """);
        var revised = Deserialize<RiskDraftRevisedContent>($$"""
            {"tenant_id":"{{TenantId}}","program_id":"{{ProgramId}}","risk_id":"{{riskId}}","revision":2,"content":{{ContentJson}},"actor_member_id":"{{MemberId}}","actor_display":"Second display","changed_at":"2026-09-23T12:01:00+00:00"}
            """);

        // Act
        await using var native = new RiskDraftSourceFixture();
        var rules = new RiskDraftRules(TenantId, riskId);
        rules.Apply(created);
        rules.Apply(revised);
        await RiskDraftSeeds.WriteAsync(native.Writer, native.Content, rules);
        var replayed = await native.Reader.HydrateAsync(new RiskDraft(TenantId, riskId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(replayed.IsCreated);
        Assert.Equal(2, replayed.Revision);
        Assert.Null(created.StoredActor);
        Assert.Null(revised.StoredActor);
        Assert.Equal(ActorReference.ForMember(MemberId, "First display"), created.Actor);
        Assert.Equal(ActorReference.ForMember(MemberId, "Second display"), revised.Actor);
    }

    [Fact]
    public void ShouldSerializeMemberLastChangedByGivenPrePrDraftViewJson()
    {
        // Arrange
        var json = $$"""
            {"tenant_id":"{{TenantId}}","program_id":"{{ProgramId}}","risk_id":"{{Uuid.CreateVersion4()}}","identifier":"R-01","revision":2,"status":"draft","owner_resolution":"unresolved","content":{{ContentJson}},"last_changed_by_member_id":"{{MemberId}}","last_changed_by_display":"Second display","last_changed_at":"2026-09-23T12:01:00+00:00"}
            """;

        // Act
        var output = JsonNode.Parse(JsonSerializer.Serialize(Deserialize<RiskDraftView>(json),
            ComplianceCoreJsonContext.Default.RiskDraftView))!;

        // Assert
        Assert.Equal("member", (string?)output["last_changed_by"]?["kind"]);
        Assert.Equal(MemberId.ToString(), (string?)output["last_changed_by"]?["id"]);
        Assert.Equal("Second display", (string?)output["last_changed_by"]?["display"]);
    }

    [Fact]
    public void ShouldSerializeMemberActorGivenPrePrRevisionViewJson()
    {
        // Arrange
        var json = $$"""
            {"tenant_id":"{{TenantId}}","program_id":"{{ProgramId}}","risk_id":"{{Uuid.CreateVersion4()}}","identifier":"R-01","revision":1,"content":{{ContentJson}},"changed_by_member_id":"{{MemberId}}","changed_by_display":"First display","changed_at":"2026-09-23T12:00:00+00:00"}
            """;

        // Act
        var output = JsonNode.Parse(JsonSerializer.Serialize(
            Deserialize<RiskDraftRevisionView>(json),
            ComplianceCoreJsonContext.Default.RiskDraftRevisionView))!;

        // Assert
        Assert.Equal("member", (string?)output["actor"]?["kind"]);
        Assert.Equal(MemberId.ToString(), (string?)output["actor"]?["id"]);
        Assert.Equal("First display", (string?)output["actor"]?["display"]);
    }

    static T Deserialize<T>(string json) where T : class =>
        Assert.IsType<T>(JsonSerializer.Deserialize(json,
            ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(T))!));

    static RiskDraftContent Content() => new("Provider outage", "Provider unavailable",
        "Requests cannot be processed", "Management note");
}
