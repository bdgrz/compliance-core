using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Events;
using Badger.Features.Work.Models;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Badger.Tests.Features.Work.Tests;

public sealed class WeeklyWorkDigestLiveOwnerTests
{
    static readonly DateOnly Week = new(2026, 11, 2);
    static readonly DateTimeOffset Now = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldKeepIndependentOwnerGivenDifferentMemberWeekOrTenant()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();

        // Act
        var first = WeeklyWorkDigest.ForDelivery(tenant, member, Week);
        var otherWeek = WeeklyWorkDigest.ForDelivery(tenant, member, Week.AddDays(7));
        var otherMember = WeeklyWorkDigest.ForDelivery(tenant, Uuid.CreateVersion4(), Week);
        var otherTenant = WeeklyWorkDigest.ForDelivery(Uuid.CreateVersion4(), member, Week);

        // Assert
        Assert.NotEqual(first.Stream, otherWeek.Stream);
        Assert.NotEqual(first.Stream, otherMember.Stream);
        Assert.NotEqual(first.Stream, otherTenant.Stream);
    }

    [Fact]
    public void ShouldFreezeSentFactsAndPreventSecondOutcomeGivenSuccessfulDelivery()
    {
        // Arrange
        var owner = NewOwner();
        Assert.True(owner.ScheduleDelivery(new WorkDigestScheduleWindow(Week, "UTC", Now), TimeSpan.FromDays(6), Now));
        Assert.True(owner.StartDeliveryAttempt(Now));
        var key = Uuid.CreateVersion4();
        var message = new WorkDigestDeliveryMessage(owner.ReadDelivery().MessageId, "member@example.com", "Digest", "Work", [key]);

        // Act
        var sent = owner.RecordWeeklySent(message, Now.AddSeconds(1));
        var repeated = owner.RecordWeeklySent(message, Now.AddSeconds(2));
        var skipped = owner.RecordWeeklySkipped("empty", Now.AddSeconds(3));

        // Assert
        Assert.True(sent);
        Assert.False(repeated);
        Assert.False(skipped);
        Assert.Equal("sent", owner.ReadDelivery().Status);
        var fact = Assert.Single(new AggregateScenario<WeeklyWorkDigest>(owner).PendingEvents.OfType<WeeklyWorkDigestSent>());
        Assert.Equal([key], fact.ItemKeys);
        Assert.Equal("member@example.com", fact.Destination);
        Assert.Equal("UTC", fact.TimeZoneId);
        Assert.Equal(Week, fact.WeekOf);
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("opted_out")]
    [InlineData("no_verified_email")]
    [InlineData("inactive_member")]
    public void ShouldRecordOneSkippedFactGivenFailedCurrentEligibility(string reason)
    {
        // Arrange
        var owner = NewOwner();
        Assert.True(owner.ScheduleDelivery(new WorkDigestScheduleWindow(Week, "UTC", Now), TimeSpan.FromDays(6), Now));

        // Act
        var first = owner.RecordWeeklySkipped(reason, Now);
        var repeated = owner.RecordWeeklySkipped(reason, Now.AddSeconds(1));

        // Assert
        Assert.True(first);
        Assert.False(repeated);
        var fact = Assert.Single(new AggregateScenario<WeeklyWorkDigest>(owner).PendingEvents.OfType<WeeklyWorkDigestSkipped>());
        Assert.Equal(reason, fact.Reason);
        Assert.Equal("skipped", owner.ReadDelivery().Status);
    }

    [Fact]
    public void ShouldRefuseAnotherAttemptOrOutcomeGivenUnknownDelivery()
    {
        // Arrange
        var owner = NewOwner();
        Assert.True(owner.ScheduleDelivery(new WorkDigestScheduleWindow(Week, "UTC", Now), TimeSpan.FromDays(6), Now));
        Assert.True(owner.StartDeliveryAttempt(Now));
        Assert.True(owner.RecordDeliveryUnknown(Now.AddSeconds(1), "transport_ambiguous"));
        var message = new WorkDigestDeliveryMessage(owner.ReadDelivery().MessageId, "member@example.com", "Digest", "Work",
            [Uuid.CreateVersion4()]);
        var recorded = new AggregateScenario<WeeklyWorkDigest>(owner).PendingEvents.Count;

        // Act
        var started = owner.StartDeliveryAttempt(Now.AddHours(1));
        var retried = owner.RetryRejectedDelivery(Now.AddHours(1), 3, TimeSpan.FromMinutes(5));
        var skipped = owner.RecordWeeklySkipped("opted_out", Now.AddHours(1));
        var sent = owner.RecordWeeklySent(message, Now.AddHours(1));
        var expired = owner.ExpireDelivery(Now.AddDays(7));

        // Assert
        Assert.False(started);
        Assert.False(retried);
        Assert.False(skipped);
        Assert.False(sent);
        Assert.False(expired);
        Assert.Equal("unknown", owner.ReadDelivery().Status);
        Assert.Equal(recorded, new AggregateScenario<WeeklyWorkDigest>(owner).PendingEvents.Count);
    }

    static WeeklyWorkDigest NewOwner() => WeeklyWorkDigest.ForDelivery(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Week);
}
