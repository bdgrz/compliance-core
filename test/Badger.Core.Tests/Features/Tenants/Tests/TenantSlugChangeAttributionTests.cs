using System.Text.Json;
using Badger;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Events;
using Badger.Tests;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantSlugChangeAttributionTests
{
    [Fact]
    public void ShouldRetainRequesterAndTimeGivenReplayBeforeSlugConfirmation()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var ownerId = Uuid.CreateVersion4();
        var tenant = new Tenant(tenantId);
        Assert.True(tenant.Register(ownerId, "Acme", "acme").IsSuccess);
        Assert.True(tenant.ConfirmSlug("acme").IsSuccess);
        var memberId = RbacIds.Member(tenantId, Uuid.CreateVersion4());
        var requestedBy = ActorReference.ForMember(memberId, "Org Admin");
        var requestedAt = new DateTimeOffset(2026, 10, 3, 18, 30, 0, TimeSpan.Zero);
        Assert.True(tenant.RequestSlugChange("acme-next", requestedBy, requestedAt).IsSuccess);
        var history = new AggregateScenario<Tenant>(tenant).PendingEvents.ToArray();
        var requested = Assert.Single(history.OfType<TenantSlugChangeRequested>());
        var encoded = JsonSerializer.Serialize(requested,
            ComplianceCoreJsonContext.Default.TenantSlugChangeRequested);
        var persisted = JsonSerializer.Deserialize(encoded,
            ComplianceCoreJsonContext.Default.TenantSlugChangeRequested);
        Assert.NotNull(persisted);
        var replayHistory = history.Select(domainEvent =>
            domainEvent is TenantSlugChangeRequested ? persisted : domainEvent).ToArray();
        var replayed = new AggregateScenario<Tenant>(new Tenant(tenantId))
            .Given(replayHistory).Aggregate;

        // Act
        var confirmation = replayed.ConfirmSlug("acme-next");
        var confirmed = Assert.Single(new AggregateScenario<Tenant>(replayed).PendingEvents
            .OfType<TenantSlugChanged>());

        // Assert
        Assert.True(confirmation.IsSuccess);
        Assert.Equal("acme-next", replayed.CurrentSlug);
        Assert.Equal(requestedBy, confirmed.RequestedBy);
        Assert.Equal(requestedAt, confirmed.RequestedAt);
    }
}
