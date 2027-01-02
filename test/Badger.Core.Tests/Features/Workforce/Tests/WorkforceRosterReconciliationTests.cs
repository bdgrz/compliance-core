using Cntryl.Portia;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Services;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Models;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Features.Workforce.Tests;

public sealed class WorkforceRosterReconciliationTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);
    static readonly DateOnly Today = new(2026, 9, 30);
    static readonly ActorReference Author = ActorReference.ForMember(Uuid.CreateVersion4(), "Author");

    [Fact]
    public void ShouldReportNothingGivenLinkedActiveRoster()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var person = Person(tenantId, "Ada", "ada@example.com", userId);

        // Act
        var observations = WorkforceRosterReconciliation.Evaluate(tenantId, [person],
            [Relationship(tenantId, person.PersonId, "E-1", "active")],
            [Member(tenantId, userId)], Today);

        // Assert
        Assert.Empty(observations);
    }

    [Fact]
    public void ShouldReportNothingGivenDeprovisionedLinkedAndUnrosteredMembers()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var departedUser = Uuid.CreateVersion4();
        var unrosteredUser = Uuid.CreateVersion4();
        var departed = Person(tenantId, "Ada", null, departedUser);

        // Act
        var observations = WorkforceRosterReconciliation.Evaluate(tenantId, [departed],
            [Relationship(tenantId, departed.PersonId, "E-1", "ended")],
            [Member(tenantId, departedUser) with { IsDeprovisioned = true },
             Member(tenantId, unrosteredUser) with { IsDeprovisioned = true }], Today);

        // Assert
        Assert.Empty(observations);
    }

    [Fact]
    public void ShouldReportMissingDuplicateConflictingStaleAndAccessOnlyGivenManualRoster()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var sharedUser = Uuid.CreateVersion4();
        var leaverUser = Uuid.CreateVersion4();
        var unrosteredUser = Uuid.CreateVersion4();
        var departedUser = Uuid.CreateVersion4();
        var firmUser = Uuid.CreateVersion4();
        var missing = Person(tenantId, "Mia", "shared@example.com");
        var twinA = Person(tenantId, "Tom A", null, sharedUser);
        var twinB = Person(tenantId, "Tom B", "SHARED@example.com", sharedUser);
        var leaver = Person(tenantId, "Lee", null, leaverUser);
        var departed = Person(tenantId, "Dee", null, departedUser);
        WorkRelationshipView[] relationships =
        [
            Relationship(tenantId, twinA.PersonId, "E-1", "active"),
            Relationship(tenantId, twinB.PersonId, "E-2", "active"),
            Relationship(tenantId, leaver.PersonId, "E-3", "ended", endDate: Today.AddDays(-3)),
            Relationship(tenantId, departed.PersonId, "E-4", "active", endDate: Today.AddDays(-1)),
            Relationship(tenantId, departed.PersonId, "E-5", "pending",
                startDate: Today.AddDays(-2)),
        ];
        TenantMembershipView[] memberships =
        [
            Member(tenantId, sharedUser), Member(tenantId, leaverUser),
            Member(tenantId, unrosteredUser),
            Member(tenantId, Uuid.CreateVersion4()) with { IsSuspended = true },
            Member(tenantId, firmUser) with { Affiliation = "firm_staff" },
        ];

        // Act
        var observations = WorkforceRosterReconciliation.Evaluate(tenantId,
            [missing, twinA, twinB, leaver, departed], relationships, memberships, Today);
        var reasons = observations.Select(item => $"{item.Kind}:{item.Reason}").Order().ToList();
        var again = WorkforceRosterReconciliation.Evaluate(tenantId,
            [departed, leaver, twinB, twinA, missing], [.. relationships.Reverse()], memberships,
            Today);

        // Assert
        Assert.Equal(
        [
            "access_only:member_not_on_roster",
            "conflicting:ended_worker_retains_access",
            "duplicate:member_linked_to_several_people",
            "duplicate:shared_work_email",
            "missing:no_work_relationship",
            "stale:end_date_passed",
            "stale:linked_member_missing",
            "stale:start_date_passed",
        ], reasons);
        Assert.All(observations, item => Assert.Equal("open", item.Status));
        Assert.All(observations, item => Assert.Equal(tenantId, item.TenantId));
        Assert.Equal([unrosteredUser],
            observations.Single(item => item.Kind == "access_only").UserIds);
        Assert.Equal(new[] { missing.PersonId, twinB.PersonId }
                .OrderBy(id => id.ToString(), StringComparer.Ordinal),
            observations.Single(item => item.Reason == "shared_work_email").PersonIds);
        Assert.Equal([leaverUser],
            observations.Single(item => item.Kind == "conflicting").UserIds);
        Assert.Equal(observations.Select(item => item.ObservationId).Order(),
            again.Select(item => item.ObservationId).Order());
        Assert.Equal(observations.Count,
            observations.Select(item => item.ObservationId).Distinct().Count());
    }

    [Fact]
    public void ShouldReportEveryRetainedMemberGivenEndedWorkerWithSeveralLinks()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        var leaver = Person(tenantId, "Lee", null, first, second);

        // Act
        var observations = WorkforceRosterReconciliation.Evaluate(tenantId, [leaver],
            [Relationship(tenantId, leaver.PersonId, "E-1", "ended")],
            [Member(tenantId, first), Member(tenantId, second)], Today);

        // Assert
        Assert.All(observations, item => Assert.Equal("ended_worker_retains_access", item.Reason));
        Assert.Equal(new[] { first, second }.OrderBy(id => id.ToString(), StringComparer.Ordinal),
            observations.SelectMany(item => item.UserIds).OrderBy(id => id.ToString(), StringComparer.Ordinal));
    }

    [Fact]
    public void ShouldIssueNewObservationGivenStaleRelationshipRevised()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var person = Person(tenantId, "Ada", null, userId);
        var stale = Relationship(tenantId, person.PersonId, "E-1", "active",
            endDate: Today.AddDays(-1));

        // Act
        var first = Assert.Single(WorkforceRosterReconciliation.Evaluate(tenantId, [person],
            [stale], [Member(tenantId, userId)], Today));
        var later = Assert.Single(WorkforceRosterReconciliation.Evaluate(tenantId, [person],
            [stale with { Revision = 2, EndDate = Today.AddDays(-2) }], [Member(tenantId, userId)],
            Today));

        // Assert
        Assert.NotEqual(first.ObservationId, later.ObservationId);
    }

    static PersonView Person(Uuid tenantId, string name, string? email, params Uuid?[] userIds) =>
        new(tenantId, Uuid.CreateVersion4(), 1, name, email, "manual", Author, Now,
            MemberLinks: [.. userIds.OfType<Uuid>().Select(userId => PersonLinks.For(tenantId, userId))]);

    static WorkRelationshipView Relationship(Uuid tenantId, Uuid personId, string workerId,
        string status, DateOnly? startDate = null, DateOnly? endDate = null) =>
        new(tenantId, WorkRelationship.IdFor(tenantId, workerId), 1, personId, workerId,
            "employee", status, startDate ?? new DateOnly(2025, 1, 6), endDate, null, null, null,
            false, "manual", Author, Now);

    static TenantMembershipView Member(Uuid tenantId, Uuid userId) => new(userId, tenantId);
}
