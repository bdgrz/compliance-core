using System.Text.Json;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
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
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
using Badger.Features.Work.Queries;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkAssignmentSourceReplayTests
{
    [Fact]
    public async Task ShouldReplayOriginalAssignmentGivenOriginalSourceWorkNowCompleted()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId, new ListWork(fixture.TenantId, fixture.ProgramId))).Items[0];
        var command = Uuid.CreateVersion4();
        var json = $$"""{"command_id":"{{command}}","tenant_id":"{{fixture.TenantId}}","program_id":"{{fixture.ProgramId}}","work_item_id":"{{item.WorkItemId}}","expected_revision":0,"assignee_member_id":"{{fixture.BackupMemberId}}","reason":"Original accountable member."}""";
        var request = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.AssignWorkItem)!;
        var original = await fixture.AsAsync(fixture.LeadUserId, request);
        var occurrence = (await fixture.OccurrencesAsync("missed")).Single(value => value.OccurrenceId == item.SourceId);
        await fixture.AsAsync(fixture.OwnerUserId, fixture.Attest(occurrence));
        await using var scope = fixture.Provider.CreateAsyncScope();

        // Act
        var replay = await scope.ServiceProvider.GetRequiredService<IRequestBus>().SendAsync(request,
            ProgramManagementServices.Actor(fixture.LeadUserId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(replay.IsSuccess, replay.Error?.Message);
        Assert.Equal(original.Item, replay.Value.Item);
        Assert.Equal(original.History, replay.Value.History);
    }

    [Fact]
    public async Task ShouldExternalizeImportedHistoryGivenLargeReadOnlyLegacyLedger()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.PlanAsync(backup: new OperatingHolder("member", fixture.BackupMemberId));
        var item = (await fixture.AsAsync(fixture.OwnerUserId, new ListWork(fixture.TenantId, fixture.ProgramId))).Items[0];
        var events = new List<DomainEvent>();
        var actor = ActorReference.ForMember(fixture.LeadMemberId, "Lead");
        for (var index = 0; index < 256; index++)
            events.Add(DomainEventSeed.Attach(new WorkItemAssigned(fixture.TenantId, fixture.ProgramId,
                item.WorkItemId, index + 1, "reassign", fixture.OwnerMemberId, fixture.OwnerMemberId,
                new string('a', 2000), actor, DateTimeOffset.UtcNow), fixture.ProgramId, (ulong)index + 1));
        var legacy = new EventStreamAddress(fixture.TenantId.ToString(), "work-assignments", fixture.ProgramId.ToString());
        await fixture.Provider.GetRequiredService<IEventStore>().AppendAsync(legacy, 0, events, TestContext.Current.CancellationToken);
        var command = Uuid.CreateVersion4();
        var json = $$"""{"command_id":"{{command}}","tenant_id":"{{fixture.TenantId}}","program_id":"{{fixture.ProgramId}}","work_item_id":"{{item.WorkItemId}}","expected_revision":256,"assignee_member_id":"{{fixture.BackupMemberId}}","reason":"Preserve the exact existing history."}""";
        var request = JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.DelegateWorkItem)!;
        var result = await fixture.AsAsync(fixture.OwnerUserId, request);
        var native = new List<DomainEvent>();
        await foreach (var value in fixture.Provider.GetRequiredService<IDomainEventReader>().ReadAsync(
            new EventStreamAddress(fixture.TenantId.ToString(), WorkItemAssignment.Area,
                WorkItemAssignment.IdFor(fixture.ProgramId, item.WorkItemId).ToString()), 0))
            native.Add(value.Event);

        // Act
        var imported = Assert.Single(native, value => value.GetType().Name.EndsWith("HistoryImported", StringComparison.Ordinal));
        var bytes = JsonSerializer.SerializeToUtf8Bytes(imported, ComplianceCoreJsonMetadata.Default.GetTypeInfo(imported.GetType())!);

        // Assert
        Assert.True(bytes.Length < 409_600, $"The imported native fact retained {bytes.Length} bytes of cumulative history.");
        Assert.Equal(257, result.History.Count);
        Assert.Equal(1, result.History[0].Revision);
        Assert.Equal(257, result.History[^1].Revision);
    }
}
