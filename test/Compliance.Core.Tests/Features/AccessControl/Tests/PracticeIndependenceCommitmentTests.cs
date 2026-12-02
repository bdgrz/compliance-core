using System.Reflection;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.History;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Rules;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.Kernel.Services;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Remediation.Rules;
using Bdgrz.Compliance.Features.Risks.Models;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.AccessControl.Events;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.Proofs.Models;
using Bdgrz.Compliance.Features.Providers.Aggregates;
using Bdgrz.Compliance.Features.Providers.Projections;
using Bdgrz.Compliance.Features.Retention.Commands;
using Bdgrz.Compliance.Features.SourceUse.Models;
using Bdgrz.Compliance.Features.SourceUse.Services;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Aggregates;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class PracticeIndependenceCommitmentTests
{
    static readonly ImmutableContentRef Intent = new(Uuid.Parse("00000000-0000-4000-8000-0000000000f5",
        System.Globalization.CultureInfo.InvariantCulture), new string('c', 64), 2, "application/json",
        "engagement-independence-intent.v1");

    [Theory]
    [InlineData("reserve", "root")]
    [InlineData("reserve", "logical")]
    [InlineData("reserve", "generation")]
    [InlineData("commit", "root")]
    [InlineData("commit", "logical")]
    [InlineData("commit", "generation")]
    [InlineData("settle", "root")]
    [InlineData("settle", "logical")]
    [InlineData("settle", "generation")]
    public void ShouldRefuseWithoutFactGivenInvalidSourceUseIdentity(string command, string invalid)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var owner = new PracticeIndependenceCommitment(tenant, PracticeSubjectKind.Staff, Uuid.CreateVersion4(),
            practice: "attest", engagementId: Uuid.CreateVersion4());
        var root = invalid == "root" ? Uuid.Empty : Uuid.CreateVersion4();
        var logical = invalid == "logical" ? Uuid.Empty : Uuid.CreateVersion4();
        var operation = new OperationProvenance(logical, root, null, command,
            ActorReference.ForFirmStaff(Uuid.CreateVersion4(), "Staff"), owner.Stream, "initial", 1,
            new string('a', 64), IndependenceHost.At, owner.Stream, owner.Stream);
        var generation = invalid == "generation" ? -1 : 1;

        // Act
        var result = command switch
        {
            "reserve" => owner.Reserve(operation, Intent, generation),
            "commit" => owner.Commit(operation, Intent, generation, "attest", Uuid.CreateVersion4()),
            _ => owner.SettleReservation(operation, Intent, generation),
        };

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.Empty(new AggregateScenario<PracticeIndependenceCommitment>(owner).PendingEvents);
    }

    [Fact]
    public void ShouldRetainLiveCommitmentUntilSettlementGivenReplayedReservationAndCommitment()
    {
        // Arrange
        var (owner, key, reserved, committed, settled) = ReplayFacts();
        _ = DomainEventSeed.Attach(reserved, owner.Id, 1);
        _ = DomainEventSeed.Attach(committed, owner.Id, 2);
        _ = DomainEventSeed.Attach(settled, owner.Id, 3);
        var live = new AggregateScenario<PracticeIndependenceCommitment>(owner)
            .Given(reserved, committed).Aggregate;

        // Act
        var afterSettlement = new AggregateScenario<PracticeIndependenceCommitment>(
            new PracticeIndependenceCommitment(owner.TenantId, owner.Kind, owner.SubjectId, selectedReservation: key))
            .Given(reserved, committed, settled).Aggregate;

        // Assert
        Assert.Equal(committed, live.CommitmentOf(key));
        Assert.True(live.Uses.HasActiveUse);
        Assert.Equal(committed, afterSettlement.CommitmentOf(key));
        Assert.False(afterSettlement.Uses.HasActiveUse);
        Assert.Equal(1UL, afterSettlement.Revision);
        Assert.Equal("attest", afterSettlement.Practice);
    }

    [Theory]
    [InlineData("reservation_owner")]
    [InlineData("reservation_practice")]
    [InlineData("commitment_engagement")]
    [InlineData("commitment_revision")]
    public void ShouldRejectInvalidPracticeFactsGivenReplay(string fault)
    {
        // Arrange
        var (owner, _, reserved, committed, _) = ReplayFacts();
        var invalidReservation = fault switch
        {
            "reservation_owner" => reserved with { Owner = new EventStreamAddress("foreign", "foreign", "foreign") },
            "reservation_practice" => reserved with { Practice = "invalid" },
            _ => reserved,
        };
        var invalidCommitment = fault switch
        {
            "commitment_engagement" => committed with { EngagementId = Uuid.CreateVersion4() },
            "commitment_revision" => committed with { Revision = 2 },
            _ => committed,
        };
        var reservation = DomainEventSeed.Attach(invalidReservation, owner.Id, 1);
        var commitment = DomainEventSeed.Attach(invalidCommitment, owner.Id, 2);

        // Act
        var error = Record.Exception(() => new AggregateScenario<PracticeIndependenceCommitment>(owner)
            .Given(reservation, commitment));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    static (PracticeIndependenceCommitment Owner, ReservationKey Key, PracticeIndependenceReserved Reserved,
        PracticeIndependenceCommitted Committed, PracticeIndependenceReservationSettled Settled) ReplayFacts()
    {
        var owner = new PracticeIndependenceCommitment(Uuid.CreateVersion4(), PracticeSubjectKind.Staff, Uuid.CreateVersion4());
        var stream = owner.Stream;
        var root = Uuid.CreateVersion4();
        var engagement = Uuid.CreateVersion4();
        var actor = new ActorReference("firm_staff", Uuid.CreateVersion4().ToString(), "Staff");
        OperationProvenance Operation(string command) => new(Uuid.CreateVersion4(), root, null, command,
            actor, stream, "initial", 1, new string('a', 64), IndependenceHost.At, stream, stream, stream);
        var key = new ReservationKey(root, stream, 1, stream, "actual_staff_assignment");
        return (owner, key,
            new PracticeIndependenceReserved(stream, 0, 1, Intent, null,
                Operation(nameof(ReservePracticeIndependence)), null, null, "attest", engagement),
            new PracticeIndependenceCommitted(stream, 1, 1, Intent, null,
                Operation(nameof(CommitPracticeIndependence)), null, null, "attest", engagement),
            new PracticeIndependenceReservationSettled(stream, 1, 1, Intent, null,
                Operation(nameof(SettlePracticeIndependenceReservation)), null, null));
    }

    [Fact]
    public async Task ShouldKeepIndependentPracticeReservationsGivenSameRootOnDifferentFirstOwners()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        var root = Uuid.CreateVersion4();
        var stream = PracticeSubjects.Stream(host.Tenant, PracticeSubjectKind.Staff, subject);
        var executor = host.Scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        async Task ApplyAsync(Uuid engagement)
        {
            var firstOwner = new ServiceEngagementIndependence(host.Tenant, engagement).Stream;
            var key = new ReservationKey(root, firstOwner, 1, stream, "actual_staff_assignment");
            OperationProvenance Child(string kind) => new(Uuid.CreateVersion4(), root, null, kind,
                host.MemberReference, stream, "initial", 1, new string('a', 64), IndependenceHost.At, stream, stream, firstOwner);
            var reserve = Child(nameof(ReservePracticeIndependence));
            var commit = Child(nameof(CommitPracticeIndependence));
            var settle = Child(nameof(SettlePracticeIndependenceReservation));
            var held = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff,
                subject, reserve.LogicalId, "attest", engagement).ForSourceUses(key), owner =>
                AggregateOutcome.Commit(owner.Reserve(reserve, Intent, 1)), new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            Assert.True(held.IsSuccess, held.Error?.Message);
            var committed = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff,
                subject, commit.LogicalId).ForSourceUses(key), owner => AggregateOutcome.Commit(owner.Commit(commit, Intent, 1,
                "attest", engagement)), new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            Assert.True(committed.IsSuccess, committed.Error?.Message);
            var settled = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff,
                subject, settle.LogicalId).ForSourceUses(key), owner => AggregateOutcome.Commit(owner.SettleReservation(settle, Intent, 1)),
                new RequestDispatchContext(RequestActor.System), CancellationToken.None);
            Assert.True(settled.IsSuccess, settled.Error?.Message);
        }
        await ApplyAsync(Uuid.CreateVersion4());

        // Act
        var failure = await Record.ExceptionAsync(() => ApplyAsync(Uuid.CreateVersion4()));

        // Assert
        Assert.Null(failure);
        Assert.Equal(2UL, (await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff, subject))).Revision);
    }

    [Fact]
    public async Task ShouldKeepBoundedPracticeAuthorityGivenManySettledPermanentCommitments()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        for (var index = 0; index < 32; index++)
            await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.CanonicalUser,
                subject, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference, IndependenceHost.At);

        // Act
        var owner = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.CanonicalUser, subject));
        var growing = typeof(PracticeIndependenceCommitment).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Where(field => field.GetValue(owner) is global::System.Collections.ICollection { Count: > 1 }).ToArray();

        // Assert
        Assert.Empty(growing);
        Assert.Equal(32UL, owner.Revision);
        Assert.True(owner.Serves("attest"));
        Assert.False(owner.Uses.HasActiveUse);
    }

    [Fact]
    public void ShouldKeepStaffAndCanonicalUserSubjectsApartGivenSameIdentityAndOrderPracticeBeforeServiceEpoch()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var subject = Uuid.CreateVersion4();

        // Act
        var staff = new PracticeIndependenceCommitment(tenant, PracticeSubjectKind.Staff, subject);
        var user = new PracticeIndependenceCommitment(tenant, PracticeSubjectKind.CanonicalUser, subject);
        var again = new PracticeIndependenceCommitment(tenant, PracticeSubjectKind.Staff, subject);
        var other = new PracticeIndependenceCommitment(Uuid.CreateVersion4(), PracticeSubjectKind.Staff, subject);

        // Assert
        Assert.NotEqual(staff.Id, user.Id);
        Assert.Equal(staff.Id, again.Id);
        Assert.NotEqual(staff.Id, other.Id);
        Assert.Equal(AggregateIdentity.Create(nameof(PracticeIndependenceCommitment), tenant, "staff", subject), staff.Id);
        Assert.Equal(new EventStreamAddress(tenant.ToString(), "client-practice-commitments", $"staff:{subject}"),
            staff.Stream);
        Assert.Equal(new EventStreamAddress(tenant.ToString(), "client-practice-commitments",
            $"canonical_user:{subject}"), user.Stream);
        Assert.True(StreamKeyOrder.Instance.Compare(PracticeSubjects.Key(staff.Stream),
            PracticeSubjects.Key(new ClientServiceIndependence(tenant).Stream)) < 0);
    }

    [Fact]
    public async Task ShouldCommitPermanentlyGivenExactActiveReservationAndKeepItAfterSettlement()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (subject, engagement, operation) = (Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());

        // Act
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff, subject,
            "attest", engagement, operation, host.MemberReference, IndependenceHost.At);
        var owner = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff,
            subject).ForSourceUse(candidate => new ReservationKey(operation, candidate.Stream, 1, candidate.Stream, "actual_staff_assignment")));

        // Assert
        Assert.Equal("attest", owner.Practice);
        Assert.True(owner.IsCommitted);
        Assert.Equal(1UL, owner.Revision);
        var history = await PracticeCommitmentHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), owner, TestContext.Current.CancellationToken);
        var committed = Assert.Single(history.Commitments);
        Assert.Equal(engagement, committed.EngagementId);
        Assert.Equal(operation, committed.Operation.RootOperationId);
        Assert.False(owner.Uses.HasActiveUse);
        Assert.True(owner.Uses.Find(new Bdgrz.Compliance.Features.SourceUse.Models.ReservationKey(operation,
            owner.Stream, 1, owner.Stream, "actual_staff_assignment")) is { IsSettled: true, GrantFact: not null });
        Assert.True(owner.Serves("attest"));
        Assert.False(owner.Serves("advisory"));
    }

    [Fact]
    public async Task ShouldRefuseCommitmentGivenNoActiveReservationOfTheSameOperation()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        var executor = host.Scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var stream = PracticeSubjects.Stream(host.Tenant, PracticeSubjectKind.Staff, subject);
        var provenance = new OperationProvenance(Uuid.CreateVersion4(), Uuid.CreateVersion4(), null,
            nameof(CommitPracticeIndependence), host.MemberReference, stream, "initial", 1, new string('a', 64),
            IndependenceHost.At, stream, stream);

        // Act
        var unreserved = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.Staff, subject), owner => AggregateOutcome.Commit(owner.Commit(provenance, Intent, 1,
            "attest", Uuid.CreateVersion4())), new RequestDispatchContext(RequestActor.System), CancellationToken.None);

        // Assert
        Assert.False(unreserved.IsSuccess);
        Assert.True(unreserved.Error!.IsTransient);
        Assert.Empty(await host.EventsAsync<PracticeIndependenceCommitted>(stream));
    }

    [Fact]
    public async Task ShouldRefuseReservationAndCommitmentGivenPermanentOppositePractice()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.CanonicalUser,
            subject, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference, IndependenceHost.At);
        var owner = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.CanonicalUser, subject));

        // Act
        var opposite = owner.PrepareReservation(Uuid.CreateVersion4(), "advisory");
        var same = owner.PrepareReservation(Uuid.CreateVersion4(), "attest");
        var invalid = owner.PrepareReservation(Uuid.CreateVersion4(), "unknown");

        // Assert
        Assert.False(opposite.IsSuccess);
        Assert.False(opposite.Error!.IsTransient);
        Assert.Equal(RequestErrorKind.Conflict, opposite.Error.Kind);
        Assert.True(same.IsSuccess);
        Assert.Equal(RequestErrorKind.Validation, invalid.Error?.Kind);
    }

    [Fact]
    public async Task ShouldWaitAndAllowTheSamePracticeGivenAnotherOperationHoldsTheOppositePractice()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var subject = Uuid.CreateVersion4();
        var executor = host.Scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        var stream = PracticeSubjects.Stream(host.Tenant, PracticeSubjectKind.Staff, subject);
        OperationProvenance Reserve(Uuid operation) => new(Uuid.CreateVersion4(), operation, null,
            nameof(ReservePracticeIndependence), host.MemberReference, stream, "initial", 1, new string('a', 64),
            IndependenceHost.At, stream, stream);
        var holder = Uuid.CreateVersion4();
        var held = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant, PracticeSubjectKind.Staff,
            subject, Uuid.Empty, "attest", Uuid.CreateVersion4()), owner => AggregateOutcome.Commit(
            owner.Reserve(Reserve(holder), Intent, 1)), new RequestDispatchContext(RequestActor.System),
            CancellationToken.None);
        Assert.True(held.IsSuccess, held.Error?.Message);

        // Act
        var opposite = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.Staff, subject, Uuid.Empty, "advisory", Uuid.CreateVersion4()), owner =>
            AggregateOutcome.Commit(owner.Reserve(Reserve(Uuid.CreateVersion4()), Intent, 1)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        var sameOperation = Uuid.CreateVersion4();
        var sameProvenance = Reserve(sameOperation);
        var same = await executor.ExecuteAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.Staff, subject, sameProvenance.LogicalId, "attest", Uuid.CreateVersion4()).ForSourceUse(candidate =>
                new ReservationKey(sameOperation, stream, 1, candidate.Stream, "actual_staff_assignment")), owner =>
            AggregateOutcome.Commit(owner.Reserve(sameProvenance, Intent, 1)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);

        // Assert
        Assert.False(opposite.IsSuccess);
        Assert.True(opposite.Error!.IsTransient);
        Assert.True(same.IsSuccess, same.Error?.Message);
    }

    [Fact]
    public void ShouldOfferNoReleaseOperationGivenPermanentCommitmentOwner()
    {
        // Arrange
        var forbidden = new[] { "Release", "Revoke", "Remove", "Delete", "Withdraw", "Expire", "Reactivate", "Clear" };

        // Act
        var operations = typeof(PracticeIndependenceCommitment)
            .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Select(method => method.Name).ToArray();

        // Assert
        Assert.NotEmpty(operations);
        Assert.All(operations, name => Assert.DoesNotContain(forbidden, word =>
            name.Contains(word, StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(["Commit", "PrepareReservation", "Reserve", "SettleReservation"], operations
            .Where(name => name is "Commit" or "PrepareReservation" or "Reserve" or "SettleReservation")
            .Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task ShouldRefuseOppositePracticeAssignmentGivenStaffOrCanonicalUserWallInTheCommitmentOwner()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var wall = host.Scope.ServiceProvider.GetRequiredService<PracticeIndependenceWall>();
        var staff = await host.RegisterStaffAsync("attest");
        var other = await host.RegisterStaffAsync("attest");
        var engagement = Uuid.CreateVersion4();
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff,
            staff.StaffMemberId, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference,
            IndependenceHost.At);
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.CanonicalUser,
            other.UserId, "attest", Uuid.CreateVersion4(), Uuid.CreateVersion4(), host.MemberReference,
            IndependenceHost.At);

        // Act
        var staffConflict = await wall.CanAssignAsync(host.Tenant, new EngagementAssignment(host.Tenant, engagement,
            staff.StaffMemberId, staff.UserId, EngagementPractice.Advisory), TestContext.Current.CancellationToken);
        var userConflict = await wall.CanAssignAsync(host.Tenant, new EngagementAssignment(host.Tenant, engagement,
            other.StaffMemberId, other.UserId, EngagementPractice.Advisory), TestContext.Current.CancellationToken);
        var samePractice = await wall.CanAssignAsync(host.Tenant, new EngagementAssignment(host.Tenant, engagement,
            staff.StaffMemberId, staff.UserId, EngagementPractice.Attest), TestContext.Current.CancellationToken);
        var otherClient = await wall.CanAssignAsync(Uuid.CreateVersion4(), new EngagementAssignment(
            Uuid.CreateVersion4(), engagement, staff.StaffMemberId, staff.UserId, EngagementPractice.Advisory), TestContext.Current.CancellationToken);
        var invalid = await wall.CanAssignAsync(host.Tenant, new EngagementAssignment(host.Tenant, engagement,
            Uuid.Empty, staff.UserId, EngagementPractice.Advisory), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(IndependenceDecisionCode.PersonPracticeConflict, staffConflict.Code);
        Assert.Equal(IndependenceDecisionCode.PersonPracticeConflict, userConflict.Code);
        Assert.Equal(IndependenceCompartments.PersonExclusivityRuleId, staffConflict.RuleId);
        Assert.Equal(IndependenceDecisionCode.Allowed, samePractice.Code);
        Assert.Equal(IndependenceDecisionCode.AssignmentInvalid, otherClient.Code);
        Assert.Equal(IndependenceDecisionCode.AssignmentInvalid, invalid.Code);
        Assert.True(await wall.ServesAsync(host.Tenant, other.UserId, EngagementPractice.Attest, TestContext.Current.CancellationToken));
        Assert.False(await wall.ServesAsync(host.Tenant, other.UserId, EngagementPractice.Advisory, TestContext.Current.CancellationToken));
        Assert.Single(await wall.AssignmentsOfUserAsync(host.Tenant, other.UserId, TestContext.Current.CancellationToken));
        Assert.Empty(await wall.AssignmentsOfUserAsync(Uuid.CreateVersion4(), other.UserId, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShouldDenyAttestAuthorshipAndAdvisoryCompartmentGivenCommitmentOwnerWallEvenWhenEngagementClosed()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var staff = await AttestAssignmentHistoryFixture.SeedAndReturnAsync(host.Provider, host.Tenant,
            Uuid.CreateVersion4(), revoked: true);
        var management = host.Scope.ServiceProvider.GetRequiredService<ClientManagementIndependenceGuard>();
        var compartments = host.Scope.ServiceProvider.GetRequiredService<ClientCompartmentIndependenceGuard>();

        // Act
        var authorship = await management.CanAuthorAsync(host.Tenant, staff.UserId, TestContext.Current.CancellationToken);
        var advisory = await compartments.CanReadAsync(host.Tenant, staff.UserId, RecordCompartment.AdvisoryWorkingNotes, TestContext.Current.CancellationToken);
        var attest = await compartments.CanReadAsync(host.Tenant, staff.UserId, RecordCompartment.AttestInternal, TestContext.Current.CancellationToken);
        var otherClient = await management.CanAuthorAsync(Uuid.CreateVersion4(), staff.UserId, TestContext.Current.CancellationToken);
        var stranger = await management.CanAuthorAsync(host.Tenant, Uuid.CreateVersion4(), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(authorship);
        Assert.False(advisory);
        Assert.True(attest);
        Assert.True(otherClient);
        Assert.True(stranger);
    }
}
