using System.Collections;
using System.Reflection;
using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Commands;
using Badger.Features.Evidence.Queries;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Evidence.Tests;

public sealed partial class EvidenceRedactionCompositionTests
{
    [Fact]
    public async Task ShouldAllowIndependentCurrentApprovalAfterLifetimePreparationsGivenNativeHistoryBoundary()
    {
        // Arrange
        await using var fixture = await ArtifactMetadataAccessTests.Fixture.CreateAsync();
        await fixture.AllowAsync();
        var derived = await SeedDerivedAsync(fixture);
        var lead = await SeedMemberAsync(fixture, BuiltInRbac.PowerUsersTeamId(fixture.TenantId));
        await GrantPairAsync(fixture, fixture.UserId, derived);
        await GrantPairAsync(fixture, lead, derived);
        var id = Uuid.CreateVersion4();
        EvidenceRedactionView? last = null;
        for (var revision = 0; revision < 100; revision++)
        {
            var prepared = await DispatchAsync(fixture, fixture.UserId, new PrepareEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId,
                id, revision, fixture.ArtifactId, derived, "Manual lineage", $"Preparation reason {revision}"));
            Assert.True(prepared.IsSuccess, prepared.Error?.Message);
            last = prepared.Value;
        }
        var current = last!.Preparations[^1];

        // Act
        var approved = await DispatchAsync(fixture, lead, new ApproveEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId, id,
            100, current.PreparationId, current.Revision));
        var history = await DispatchAsync(fixture, lead, new GetEvidenceRedaction(fixture.TenantId, id));

        // Assert
        Assert.True(approved.IsSuccess, approved.Error?.Message);
        Assert.True(history.IsSuccess, history.Error?.Message);
        Assert.Equal(101, approved.Value.Revision);
        Assert.Equal(100, history.Value.Preparations.Count);
        Assert.Equal(current.PreparationId, Assert.Single(history.Value.Approvals).PreparationId);
        Assert.True(history.Value.ApprovalCurrent);
        Assert.Equal("Preparation reason 0", history.Value.Preparations[0].Reason);
    }

    [Fact]
    public async Task ShouldKeepCommandOwnerBoundedWithCompleteHistoryGivenNativeHistoryBoundary()
    {
        // Arrange
        await using var fixture = await ArtifactMetadataAccessTests.Fixture.CreateAsync();
        await fixture.AllowAsync();
        var derived = await SeedDerivedAsync(fixture);
        await GrantPairAsync(fixture, fixture.UserId, derived);
        var id = Uuid.CreateVersion4();
        for (var revision = 0; revision < 24; revision++)
        {
            var prepared = await DispatchAsync(fixture, fixture.UserId, new PrepareEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId,
                id, revision, fixture.ArtifactId, derived, "Manual lineage", $"Retained reason {revision}"));
            Assert.True(prepared.IsSuccess, prepared.Error?.Message);
        }

        // Act
        var current = await ProgramManagementServices.HydrateAsync(fixture.Provider, new EvidenceRedaction(fixture.TenantId, id));
        var history = await DispatchAsync(fixture, fixture.UserId, new GetEvidenceRedaction(fixture.TenantId, id));

        // Assert
        Assert.True(history.IsSuccess, history.Error?.Message);
        Assert.Equal(24, history.Value.Preparations.Count);
        Assert.Equal(24, current.Revision);
        Assert.Equal(history.Value.Preparations[^1].PreparationId, current.CurrentPreparation!.PreparationId);
        Assert.Equal("Retained reason 0", history.Value.Preparations[0].Reason);
        Assert.All(typeof(EvidenceRedaction).GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), field =>
            Assert.False(field.GetValue(current) is IEnumerable retained and not string && retained.Cast<object>().Skip(2).Any(),
                $"The command owner retains lifetime redaction history in {field.Name}."));
    }

    [Fact]
    public async Task ShouldReplayOriginalPreparationViewAfterLaterPreparationGivenNativeHistoryBoundary()
    {
        // Arrange
        await using var fixture = await ArtifactMetadataAccessTests.Fixture.CreateAsync();
        await fixture.AllowAsync();
        var derived = await SeedDerivedAsync(fixture);
        await GrantPairAsync(fixture, fixture.UserId, derived);
        var id = Uuid.CreateVersion4();
        var request = new PrepareEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId, id, 0, fixture.ArtifactId, derived, "Manual lineage", "First reason");
        var metadata = new RequestMetadata(request.CommandId, request.CommandId);
        var first = await DispatchAsync(fixture, fixture.UserId, request, metadata: metadata);
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True((await DispatchAsync(fixture, fixture.UserId, request with { CommandId = Uuid.CreateVersion4(), ExpectedRevision = 1, Reason = "Later reason" })).IsSuccess);

        // Act
        var replayed = await DispatchAsync(fixture, fixture.UserId, request, metadata: metadata);
        var current = await DispatchAsync(fixture, fixture.UserId, new GetEvidenceRedaction(fixture.TenantId, id));

        // Assert
        Assert.True(replayed.IsSuccess, replayed.Error?.Message);
        Assert.Equal(RedactionWire(first.Value), RedactionWire(replayed.Value));
        Assert.Equal(1, replayed.Value.Revision);
        Assert.Equal(2, current.Value.Revision);
        Assert.Equal(2, current.Value.Preparations.Count);
    }

    [Fact]
    public async Task ShouldReplayOriginalApprovalViewAfterLaterPreparationGivenNativeHistoryBoundary()
    {
        // Arrange
        await using var fixture = await ArtifactMetadataAccessTests.Fixture.CreateAsync();
        await fixture.AllowAsync();
        var derived = await SeedDerivedAsync(fixture);
        var lead = await SeedMemberAsync(fixture, BuiltInRbac.PowerUsersTeamId(fixture.TenantId));
        await GrantPairAsync(fixture, fixture.UserId, derived);
        await GrantPairAsync(fixture, lead, derived);
        var id = Uuid.CreateVersion4();
        var prepared = await DispatchAsync(fixture, fixture.UserId, new PrepareEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId,
            id, 0, fixture.ArtifactId, derived, "Manual lineage", "First reason"));
        Assert.True(prepared.IsSuccess, prepared.Error?.Message);
        var preparation = prepared.Value.Preparations[0];
        var request = new ApproveEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId, id, 1, preparation.PreparationId, preparation.Revision);
        var metadata = new RequestMetadata(request.CommandId, request.CommandId);
        var first = await DispatchAsync(fixture, lead, request, metadata: metadata);
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.True((await DispatchAsync(fixture, fixture.UserId, new PrepareEvidenceRedaction(Uuid.CreateVersion4(), fixture.TenantId,
            id, 2, fixture.ArtifactId, derived, "Manual lineage", "Later reason"))).IsSuccess);

        // Act
        var replayed = await DispatchAsync(fixture, lead, request, metadata: metadata);
        var current = await DispatchAsync(fixture, lead, new GetEvidenceRedaction(fixture.TenantId, id));

        // Assert
        Assert.True(replayed.IsSuccess, replayed.Error?.Message);
        Assert.Equal(RedactionWire(first.Value), RedactionWire(replayed.Value));
        Assert.True(replayed.Value.ApprovalCurrent);
        Assert.Equal(2, replayed.Value.Revision);
        Assert.False(current.Value.ApprovalCurrent);
        Assert.Equal(3, current.Value.Revision);
    }

    static string RedactionWire(EvidenceRedactionView value) => JsonSerializer.Serialize(value,
        ComplianceCoreJsonContext.Default.EvidenceRedactionView);
}
