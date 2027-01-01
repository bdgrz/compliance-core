using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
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
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.Independence.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Events;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WeeklyWorkDigestCommandIdentityTests
{
    [Fact]
    public async Task ShouldRefuseChangedOwnerRevisionGivenAlreadyAcceptedDeliveryCommandIdentity()
    {
        // Arrange
        await using var fixture = new WeeklyWorkDigestCommandHandlerTests.Fixture();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(fixture.TenantId, user);
        var digest = await fixture.ScheduleOneAsync(user);
        var schedule = await fixture.FindEventIdAsync<WeeklyWorkDigestScheduled>(digest);
        var command = Uuid.CreateVersion4();
        var first = Delivery(fixture.TenantId, member, digest, schedule, command, 1, 1);
        var handler = fixture.DeliveryHandler();
        var accepted = await handler.HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(first, schedule), CancellationToken.None);
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        var changed = Delivery(fixture.TenantId, member, digest, schedule, command, 999, 1);

        // Act
        var result = await handler.HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(changed, schedule), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        var owner = await fixture.Reader.HydrateAsync(new WeeklyWorkDigest(fixture.TenantId, digest), TestContext.Current.CancellationToken);
        Assert.Equal(2, owner.Revision);
        Assert.Equal("delivery_requested", owner.Status);
    }

    [Fact]
    public async Task ShouldRefuseReusedResultCommandGivenDifferentActualDeliveryAdmissionOnSameDigest()
    {
        // Arrange
        await using var fixture = new WeeklyWorkDigestCommandHandlerTests.Fixture();
        var user = Uuid.CreateVersion4();
        var member = RbacIds.Member(fixture.TenantId, user);
        var digest = await fixture.ScheduleOneAsync(user);
        var schedule = await fixture.FindEventIdAsync<WeeklyWorkDigestScheduled>(digest);
        var deliver = fixture.DeliveryHandler();
        var record = fixture.RecordHandler();
        var first = Delivery(fixture.TenantId, member, digest, schedule, Uuid.CreateVersion4(), 1, 1);
        Assert.True((await deliver.HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(first, schedule), CancellationToken.None)).IsSuccess);
        var firstSource = await fixture.FindEventIdAsync<WeeklyWorkDigestDeliveryRequested>(digest);
        var command = Uuid.CreateVersion4();
        var completedAt = fixture.Clock.GetUtcNow().AddMinutes(1);
        fixture.Clock.Set(completedAt);
        var failed = Recorded(fixture.TenantId, digest, firstSource, command, 2, 1, "failed", completedAt, "provider_busy");
        Assert.True((await record.HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.RecordContext(failed, firstSource), CancellationToken.None)).IsSuccess);
        fixture.Clock.Set(completedAt.AddMinutes(1));
        var next = Delivery(fixture.TenantId, member, digest, schedule, Uuid.CreateVersion4(), 3, 2);
        Assert.True((await deliver.HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.DeliveryContext(next, schedule), CancellationToken.None)).IsSuccess);
        var secondSource = Uuid.Empty;
        await foreach (var source in fixture.Events.ReadAsync(new WeeklyWorkDigest(fixture.TenantId, digest).Stream, 0, CancellationToken.None))
            if (source.Event is WeeklyWorkDigestDeliveryRequested { AttemptNumber: 2 })
                secondSource = source.Event.Metadata.EventId;
        Assert.NotEqual(Uuid.Empty, secondSource);
        fixture.Clock.Set(completedAt.AddMinutes(2));
        var reused = Recorded(fixture.TenantId, digest, secondSource, command, 4, 2, "delivered", fixture.Clock.GetUtcNow(), null);

        // Act
        var result = await record.HandleAsync(WeeklyWorkDigestCommandHandlerTests.Fixture.RecordContext(reused, secondSource), CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        var owner = await fixture.Reader.HydrateAsync(new WeeklyWorkDigest(fixture.TenantId, digest), TestContext.Current.CancellationToken);
        Assert.Equal(4, owner.Revision);
        Assert.Equal("delivery_requested", owner.Status);
    }

    static DeliverWeeklyWorkDigest Delivery(Uuid tenant, Uuid member, Uuid digest, Uuid source, Uuid command,
        long expected, int attempt)
    {
        // Extra selected CommandId is raw JSON so the same regression executes against the old DTO.
        var json = $$"""{"command_id":"{{command}}","tenant_id":"{{tenant}}","member_id":"{{member}}","digest_id":"{{digest}}","schedule_event_id":"{{source}}","expected_revision":{{expected}},"attempt_number":{{attempt}},"delivery_key":"{{WeeklyWorkDigest.DeliveryKeyFor(digest, attempt)}}"}""";
        return JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.DeliverWeeklyWorkDigest)!;
    }
    static RecordWorkDigestDelivery Recorded(Uuid tenant, Uuid digest, Uuid source, Uuid command,
        long expected, int attempt, string outcome, DateTimeOffset at, string? failure)
    {
        var failureJson = failure is null ? "null" : "\"" + failure + "\"";
        var json = $$"""{"command_id":"{{command}}","tenant_id":"{{tenant}}","digest_id":"{{digest}}","delivery_request_event_id":"{{source}}","expected_revision":{{expected}},"attempt_number":{{attempt}},"delivery_key":"{{WeeklyWorkDigest.DeliveryKeyFor(digest, attempt)}}","outcome":"{{outcome}}","attempted_at":"{{at:O}}","failure_code":{{failureJson}}}""";
        return JsonSerializer.Deserialize(json, ComplianceCoreJsonContext.Default.RecordWorkDigestDelivery)!;
    }
}
