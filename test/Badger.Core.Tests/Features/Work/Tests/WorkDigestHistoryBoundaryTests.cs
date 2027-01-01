using System.Collections;
using System.Reflection;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Tests.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Aggregates;
namespace Badger.Tests.Features.Work.Tests;

public sealed class WorkDigestHistoryBoundaryTests
{
    [Fact]
    public async Task ShouldRetainBoundedDispatchAuthorityGivenManyCompletedActualMemberWeeks()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        var dispatch = new WorkDigestDispatchRules(tenant, member);
        var start = new DateTimeOffset(2025, 1, 6, 9, 0, 0, TimeSpan.Zero);
        for (var index = 0; index < 52; index++)
        {
            var at = start.AddDays(index * 7);
            var week = DateOnly.FromDateTime(at.UtcDateTime);
            Assert.True(dispatch.Schedule(new WorkDigestScheduleWindow(week, "UTC", at), Uuid.CreateVersion4(),
                TimeSpan.FromHours(24), at));
            Assert.True(dispatch.RecordSkipped(week, at.AddMinutes(1), "email_digest_opted_out"));
        }
        var services = new ServiceCollection();
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddPortia();
        services.AddVerifiedWorkDigestReader();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await WorkDigestFacts.AppendAsync(provider, new WorkDigestDispatch(tenant, member), dispatch.PendingEvents);

        // Act
        var replayed = await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(
            new WorkDigestDispatch(tenant, member), TestContext.Current.CancellationToken);
        var retained = RetainedCollections(replayed);

        // Assert
        Assert.Equal(104UL, replayed.Version);
        Assert.True(retained <= 4, $"The dispatch owner retained {retained} historical weekly entries.");
    }

    [Fact]
    public async Task ShouldRetainBoundedAttemptAuthorityGivenManyAllowedFailedWeeklyAttempts()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        var week = new DateOnly(2026, 10, 12);
        var at = new DateTimeOffset(2026, 10, 12, 8, 0, 0, TimeSpan.Zero);
        var digest = new WeeklyWorkDigestRules(tenant, WeeklyWorkDigest.IdFor(tenant, member, week));
        var scheduler = ActorReference.ForSystemProcess(WeeklyWorkDigest.SchedulerProcessId, "Scheduler");
        var worker = ActorReference.ForSystemProcess(WeeklyWorkDigest.DeliveryProcessId, "Delivery worker");
        Assert.True(digest.Schedule(member, week, "actual-member-week", scheduler, at).IsSuccess);
        for (var attempt = 1; attempt <= 128; attempt++)
        {
            var key = WeeklyWorkDigest.DeliveryKeyFor(digest.Id, attempt);
            Assert.True(digest.RequestDelivery(digest.Revision, attempt, key, worker, at.AddMinutes(attempt * 2)).IsSuccess);
            Assert.True(digest.RecordDeliveryResult(digest.Revision, attempt, key, "failed", "provider_unavailable",
                worker, at.AddMinutes(attempt * 2 + 1)).IsSuccess);
        }
        var services = new ServiceCollection();
        var events = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(events);
        services.AddSingleton<IDomainEventReader>(events);
        services.AddPortia();
        services.AddVerifiedWorkDigestReader();
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        await WorkDigestFacts.WeeklyAsync(provider, tenant, digest.Id, digest);

        // Act
        var replayed = await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(
            new WeeklyWorkDigest(tenant, digest.Id), TestContext.Current.CancellationToken);
        var retained = RetainedCollections(replayed);

        // Assert
        Assert.Equal(257, replayed.Revision);
        Assert.Equal("delivery_failed", replayed.Status);
        Assert.True(retained <= 4, $"The weekly owner retained {retained} historical delivery attempts.");
    }

    static int RetainedCollections(Aggregate owner) => owner.GetType().GetFields(BindingFlags.Instance |
        BindingFlags.NonPublic | BindingFlags.DeclaredOnly).Select(field => field.GetValue(owner)).OfType<IEnumerable>()
        .Where(value => value is not string).Sum(value => value.Cast<object>().Count());
}
