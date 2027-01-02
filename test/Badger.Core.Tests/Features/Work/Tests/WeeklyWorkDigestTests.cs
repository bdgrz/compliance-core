using Badger.Features.Work.Aggregates;
using Badger.Features.Work.Events;
using Badger.Features.Work.Models;
using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Badger.Tests.Features.Work.Tests;

public sealed class WeeklyWorkDigestTests
{
    static readonly DateOnly Week = new(2026, 10, 5);
    static readonly DateTimeOffset Now = new(2026, 10, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ShouldKeepIndependentOwnerGivenDifferentMemberWeekOrTenant()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();

        // Act
        var first = new WeeklyWorkDigest(tenant, member, Week);
        var otherWeek = new WeeklyWorkDigest(tenant, member, Week.AddDays(7));
        var otherMember = new WeeklyWorkDigest(tenant, Uuid.CreateVersion4(), Week);
        var otherTenant = new WeeklyWorkDigest(Uuid.CreateVersion4(), member, Week);

        // Assert
        Assert.NotEqual(first.Stream, otherWeek.Stream);
        Assert.NotEqual(first.Stream, otherMember.Stream);
        Assert.NotEqual(first.Stream, otherTenant.Stream);
    }

    [Fact]
    public void ShouldFreezeScheduleAndMessageIdentityGivenRepeatedWeeklyClaim()
    {
        // Arrange
        var owner = NewOwner();
        var window = new WorkDigestScheduleWindow(Week, "America/New_York", Now.AddHours(4));

        // Act
        var claimed = owner.Schedule(window, TimeSpan.FromDays(6), Now.AddHours(4));
        var first = owner.Read();
        var repeated = owner.Schedule(window with { TimeZoneId = "UTC" }, TimeSpan.FromDays(6), Now.AddHours(5));

        // Assert
        Assert.True(claimed);
        Assert.False(repeated);
        Assert.Equal(WeeklyWorkDigest.Scheduled, first.Status);
        Assert.Equal("America/New_York", first.TimeZoneId);
        Assert.Equal(window.ScheduledAt, first.ScheduledAt);
        Assert.NotEqual(Uuid.Empty, first.MessageId);
        Assert.Equal(first, owner.Read());
        Assert.Single(Facts(owner));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(168)]
    public void ShouldNotScheduleGivenTimeOutsideTheLocalDigestWeek(int hours)
    {
        // Arrange
        var owner = NewOwner();

        // Act
        var scheduled = owner.Schedule(new WorkDigestScheduleWindow(Week, "UTC", Now), TimeSpan.FromDays(6), Now.AddHours(hours));

        // Assert
        Assert.False(scheduled);
        Assert.Equal(WeeklyWorkDigest.NotScheduled, owner.Read().Status);
        Assert.Empty(Facts(owner));
    }

    [Theory]
    [InlineData("2026-10-05", "2026-10-05T13:00:00Z", "2026-10-12T04:00:00Z")]
    [InlineData("2026-03-02", "2026-03-02T14:00:00Z", "2026-03-09T04:00:00Z")]
    public void ShouldCapRetryDeadlineAtNextLocalWeekGivenLongWindowAndDaylightSaving(string week, string scheduled, string expected)
    {
        // Arrange
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        var weekOf = DateOnly.Parse(week, culture);
        var at = DateTimeOffset.Parse(scheduled, culture);
        var owner = new WeeklyWorkDigest(Uuid.CreateVersion4(), Uuid.CreateVersion4(), weekOf);

        // Act
        var claimed = owner.Schedule(new WorkDigestScheduleWindow(weekOf, "America/New_York", at), TimeSpan.FromHours(167), at);
        var late = owner.StartAttempt(DateTimeOffset.Parse(expected, culture));

        // Assert
        Assert.True(claimed);
        Assert.Equal(DateTimeOffset.Parse(expected, culture), owner.RetryDeadline);
        Assert.False(late);
    }

    [Fact]
    public void ShouldRetryOnlyAfterItsDelayGivenDefiniteTransientRejection()
    {
        // Arrange
        var owner = ScheduledOwner();
        Assert.True(owner.StartAttempt(Now));

        // Act
        var rejected = owner.RecordTransientRejection(Now, maximumAttempts: 3, TimeSpan.FromMinutes(5));
        var pending = owner.Read();
        var early = owner.StartAttempt(Now.AddMinutes(4));
        var retried = owner.StartAttempt(Now.AddMinutes(5));

        // Assert
        Assert.True(rejected);
        Assert.Equal(WeeklyWorkDigest.RetryPending, pending.Status);
        Assert.Equal(Now.AddMinutes(5), pending.NextAttemptAt);
        Assert.False(early);
        Assert.True(retried);
        Assert.Equal(2, owner.Read().Attempts);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(3, 60 * 24 * 6)]
    public void ShouldExhaustRetriesGivenLastAttemptOrDelayPastTheDeadline(int maximumAttempts, int delayMinutes)
    {
        // Arrange
        var owner = ScheduledOwner();
        Assert.True(owner.StartAttempt(Now));

        // Act
        var rejected = owner.RecordTransientRejection(Now, maximumAttempts, TimeSpan.FromMinutes(delayMinutes));
        var retried = owner.StartAttempt(Now.AddDays(1));

        // Assert
        Assert.True(rejected);
        Assert.False(retried);
        Assert.Equal(WeeklyWorkDigest.RetryExhausted, owner.Read().Status);
    }

    [Fact]
    public void ShouldExpireWithoutAnotherAttemptGivenRetryDeadlineReached()
    {
        // Arrange
        var owner = NewOwner();
        Assert.True(owner.Schedule(new WorkDigestScheduleWindow(Week, "UTC", Now), TimeSpan.FromHours(6), Now));
        Assert.True(owner.StartAttempt(Now));
        Assert.True(owner.RecordTransientRejection(Now.AddMinutes(1), 3, TimeSpan.FromMinutes(5)));

        // Act
        var early = owner.Expire(Now.AddHours(5));
        var late = owner.StartAttempt(Now.AddHours(6));
        var expired = owner.Expire(Now.AddHours(6));

        // Assert
        Assert.False(early);
        Assert.False(late);
        Assert.True(expired);
        Assert.Equal(WeeklyWorkDigest.RetryExhausted, owner.Read().Status);
        Assert.Equal("retry_window_expired", owner.Read().FailureCode);
    }

    [Fact]
    public void ShouldFreezeSentFactsAndPreventSecondOutcomeGivenSuccessfulDelivery()
    {
        // Arrange
        var owner = ScheduledOwner();
        Assert.True(owner.StartAttempt(Now));
        var key = Uuid.CreateVersion4();
        var message = Message(owner, key);

        // Act
        var sent = owner.RecordSent(message, Now.AddSeconds(1));
        var repeated = owner.RecordSent(message, Now.AddSeconds(2));
        var skipped = owner.RecordSkipped("empty", Now.AddSeconds(3));

        // Assert
        Assert.True(sent);
        Assert.False(repeated);
        Assert.False(skipped);
        Assert.Equal(WeeklyWorkDigest.Sent, owner.Read().Status);
        var fact = Assert.Single(Facts(owner).OfType<WeeklyWorkDigestSent>());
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
        var owner = ScheduledOwner();

        // Act
        var first = owner.RecordSkipped(reason, Now);
        var repeated = owner.RecordSkipped(reason, Now.AddSeconds(1));
        var started = owner.StartAttempt(Now.AddSeconds(2));

        // Assert
        Assert.True(first);
        Assert.False(repeated);
        Assert.False(started);
        Assert.Equal(reason, Assert.Single(Facts(owner).OfType<WeeklyWorkDigestSkipped>()).Reason);
        Assert.Equal(WeeklyWorkDigest.Skipped, owner.Read().Status);
    }

    [Fact]
    public void ShouldRefuseAnotherAttemptOrOutcomeGivenUnknownDelivery()
    {
        // Arrange
        var owner = ScheduledOwner();
        Assert.True(owner.StartAttempt(Now));
        Assert.True(owner.RecordUnknown(Now.AddSeconds(1), "transport_ambiguous"));
        var recorded = Facts(owner).Count;

        // Act
        bool[] changes =
        [
            owner.StartAttempt(Now.AddHours(1)),
            owner.RecordTransientRejection(Now.AddHours(1), 3, TimeSpan.FromMinutes(5)),
            owner.RecordPermanentRejection(Now.AddHours(1), "smtp_rejected"),
            owner.RecordSkipped("opted_out", Now.AddHours(1)),
            owner.RecordSent(Message(owner, Uuid.CreateVersion4()), Now.AddHours(1)),
            owner.Expire(Now.AddDays(7)),
        ];

        // Assert
        Assert.DoesNotContain(true, changes);
        Assert.Equal(WeeklyWorkDigest.Unknown, owner.Read().Status);
        Assert.Equal(recorded, Facts(owner).Count);
    }

    static WeeklyWorkDigest NewOwner() => new(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Week);

    static WeeklyWorkDigest ScheduledOwner()
    {
        var owner = NewOwner();
        Assert.True(owner.Schedule(new WorkDigestScheduleWindow(Week, "UTC", Now), TimeSpan.FromDays(6), Now));
        return owner;
    }

    static WorkDigestDeliveryMessage Message(WeeklyWorkDigest owner, Uuid key) =>
        new(owner.Read().MessageId, "member@example.com", "Digest", "Work", [key]);

    static IReadOnlyList<DomainEvent> Facts(WeeklyWorkDigest owner) =>
        new AggregateScenario<WeeklyWorkDigest>(owner).PendingEvents;
}
