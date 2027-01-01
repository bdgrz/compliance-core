using Microsoft.Extensions.DependencyInjection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using static Badger.Tests.Testing.AcceptanceFacts;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Queries;
using Badger.Features.Exports.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class ServiceEngagementStaffAssignmentTests
{
    static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Fact]
    public async Task ShouldAssignStaffAfterTheirPermanentWallsAreCommittedGivenAcceptedEngagement()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (engagement, partner, _) = await AcceptedAsync(host);
        var assignee = await host.RegisterStaffAsync("attest");
        var command = Assign(host, engagement, assignee, 2);
        var stream = new ServiceEngagementIndependence(host.Tenant, engagement).Stream;

        // Act
        var admitted = await host.HttpAsync(command, partner.Actor);
        var beforeProcess = await host.EventsAsync<DomainEvent>(stream);
        var record = await RunAsync(host, engagement, command.CommandId);

        // Assert
        Assert.True(admitted.IsSuccess, admitted.Error?.Message);
        Assert.Equal(command.CommandId, admitted.Value!.OperationId);
        Assert.Equal(nameof(ServiceEngagementStaffAssignmentRequested), beforeProcess[^1].GetType().Name);
        Assert.Equal(ProcessState.Completed, record.State);
        var owner = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, engagement));
        Assert.Equal(3UL, owner.Revision);
        Assert.Equal("accepted", owner.Status);
        var assigned = Assert.Single(await host.EventsAsync<ServiceEngagementStaffAssigned>(stream));
        Assert.Equal(command.EffectiveFrom, assigned.EffectiveFrom);
        Assert.Equal(command.CommandId, assigned.OperationId);
        var view = (await host.SendAsync(new GetServiceEngagementAcceptance(host.Tenant, engagement))).Value!;
        Assert.Equal(2, view.Assignments.Count);
        Assert.Equal(2, view.Revision);
        var added = Assert.Single(view.Assignments, item => item.StaffMemberId == assignee.StaffMemberId);
        Assert.True(added.IsCurrent);
        Assert.Equal(command.EffectiveFrom, added.EffectiveFrom);
        Assert.Equal((await ServiceEngagementHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), owner, TestContext.Current.CancellationToken)).OperationOf(command.CommandId)!.Authorized!.DecisionAt, added.AssignedAt);
        Assert.Equal(2, (await host.SendAsync(new GetServiceEngagementAcceptanceHistory(host.Tenant, engagement)))
            .Value!.Count);
        foreach (var kind in new[] { PracticeSubjectKind.Staff, PracticeSubjectKind.CanonicalUser })
        {
            var subject = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant, kind,
                kind == PracticeSubjectKind.Staff ? assignee.StaffMemberId : assignee.UserId));
            Assert.Equal("attest", subject.Practice);
            Assert.NotNull((await PracticeCommitmentHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), subject, TestContext.Current.CancellationToken)).Commitments.SingleOrDefault(value => value.Operation.RootOperationId == command.CommandId));
            Assert.False(subject.Uses.HasActiveUse);
        }

        Assert.False((await host.HydrateAsync(new ClientServiceIndependence(host.Tenant))).Uses.HasActiveUse);
    }

    [Fact]
    public async Task ShouldRefuseAssignmentGivenEngagementIsStillADraft()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var partner = await PersonalDecisionFacts.SeedPartnerAsync(host);
        var engagement = await SeedOpenEngagementAsync(host);
        var assignee = await host.RegisterStaffAsync("attest");

        // Act
        var refused = await host.HttpAsync(Assign(host, engagement, assignee, 1), partner.Actor);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.Empty(await host.EventsAsync<ServiceEngagementStaffAssignmentRequested>(
            new ServiceEngagementIndependence(host.Tenant, engagement).Stream));
    }

    [Fact]
    public async Task ShouldRefuseAssignmentWithoutAppendGivenStaleRevisionBackdatedDateDuplicateOrWrongPractice()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (engagement, partner, _) = await AcceptedAsync(host);
        var assignee = await host.RegisterStaffAsync("attest");
        var advisory = await host.RegisterStaffAsync("advisory");
        var lead = (await host.SendAsync(new GetServiceEngagementAcceptance(host.Tenant, engagement))).Value!
            .Assignments.Single();
        var stream = new ServiceEngagementIndependence(host.Tenant, engagement).Stream;

        // Act
        var stale = await host.HttpAsync(Assign(host, engagement, assignee, 1), partner.Actor);
        var backdated = await host.HttpAsync(Assign(host, engagement, assignee, 2) with
        {
            EffectiveFrom = Today.AddDays(-1),
        }, partner.Actor);
        var duplicate = await host.HttpAsync(new AssignServiceEngagementStaff(Uuid.CreateVersion4(), host.Tenant,
            engagement, lead.StaffMemberId, 2, Today), partner.Actor);
        var wrongPractice = await host.HttpAsync(Assign(host, engagement, advisory, 2), partner.Actor);
        var unknown = await host.HttpAsync(new AssignServiceEngagementStaff(Uuid.CreateVersion4(), host.Tenant,
            engagement, Uuid.CreateVersion4(), 2, Today), partner.Actor);
        var client = await host.HttpAsync(Assign(host, engagement, assignee, 2));

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, stale.Error?.Kind);
        Assert.Equal(RequestErrorKind.Validation, backdated.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, duplicate.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, wrongPractice.Error?.Kind);
        Assert.Equal(RequestErrorKind.Conflict, unknown.Error?.Kind);
        Assert.Equal(RequestErrorKind.Forbidden, client.Error?.Kind);
        Assert.Empty(await host.EventsAsync<ServiceEngagementStaffAssignmentRequested>(stream));
    }

    [Fact]
    public async Task ShouldReplayOriginalAcknowledgementAndConflictOnChangeGivenExactAssignmentRetry()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (engagement, partner, _) = await AcceptedAsync(host);
        var assignee = await host.RegisterStaffAsync("attest");
        var command = Assign(host, engagement, assignee, 2);
        var first = await host.HttpAsync(command, partner.Actor);
        var stream = new ServiceEngagementIndependence(host.Tenant, engagement).Stream;
        var before = (await host.EventsAsync<DomainEvent>(stream)).Count;
        Assert.True((await host.SendAsync(new RecordNonattestService(host.Tenant, Uuid.CreateVersion4(), 1,
            IndependenceHost.Service()))).IsSuccess);

        // Act
        var retried = await host.HttpAsync(command, partner.Actor);
        var changedDate = await host.HttpAsync(command with { EffectiveFrom = Today.AddDays(1) }, partner.Actor);
        var changedStaff = await host.HttpAsync(command with { StaffMemberId = Uuid.CreateVersion4() }, partner.Actor);
        var changedRevision = await host.HttpAsync(command with { ExpectedRevision = 3 }, partner.Actor);

        // Assert
        Assert.True(first.IsSuccess, first.Error?.Message);
        Assert.Equal(IndependenceHost.Json(first.Value), IndependenceHost.Json(retried.Value));
        Assert.Equal(before, (await host.EventsAsync<DomainEvent>(stream)).Count);
        Assert.Equal(RequestErrorKind.Conflict, changedDate.Error?.Kind);
        Assert.False(changedStaff.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, changedRevision.Error?.Kind);
    }

    [Fact]
    public async Task ShouldRefuseAssignmentGivenPersonPermanentlyServesTheOppositePractice()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (engagement, partner, _) = await AcceptedAsync(host);
        var assignee = await host.RegisterStaffAsync("attest");
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.CanonicalUser,
            assignee.UserId, "advisory", Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            ActorReference.ForFirmStaff(partner.Staff.UserId, "Synthetic partner"), IndependenceHost.At);

        // Act
        var refused = await host.HttpAsync(Assign(host, engagement, assignee, 2), partner.Actor);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, refused.Error?.Kind);
        Assert.Contains(IndependenceCompartments.PersonExclusivityRuleId, refused.Error!.Message);
        Assert.Empty(await host.EventsAsync<ServiceEngagementStaffAssignmentRequested>(
            new ServiceEngagementIndependence(host.Tenant, engagement).Stream));
    }

    [Fact]
    public async Task ShouldRejectAssignmentAndKeepAcceptedEngagementGivenOppositePracticeCommittedBeforeReservation()
    {
        // Arrange
        await using var host = new IndependenceHost();
        var (engagement, partner, accepted) = await AcceptedAsync(host);
        var assignee = await host.RegisterStaffAsync("attest");
        var command = Assign(host, engagement, assignee, 2);
        Assert.True((await host.HttpAsync(command, partner.Actor)).IsSuccess);
        await PracticeCommitmentFacts.CommitSubjectAsync(host.Provider, host.Tenant, PracticeSubjectKind.Staff,
            assignee.StaffMemberId, "advisory", Uuid.CreateVersion4(), Uuid.CreateVersion4(),
            ActorReference.ForFirmStaff(partner.Staff.UserId, "Synthetic partner"), IndependenceHost.At);

        // Act
        var record = await RunAsync(host, engagement, command.CommandId);

        // Assert
        Assert.Equal(ProcessState.Aborted, record.State);
        var stream = new ServiceEngagementIndependence(host.Tenant, engagement).Stream;
        Assert.Single(await host.EventsAsync<ServiceEngagementStaffAssignmentRejected>(stream));
        Assert.Empty(await host.EventsAsync<ServiceEngagementAcceptanceRejected>(stream));
        Assert.Empty(await host.EventsAsync<ServiceEngagementStaffAssigned>(stream));
        var owner = await host.HydrateAsync(new ServiceEngagementIndependence(host.Tenant, engagement));
        Assert.Equal("accepted", owner.Status);
        Assert.Equal(2UL, owner.Revision);
        Assert.False(owner.HasPendingOperation);
        var lead = (await host.SendAsync(new GetServiceEngagementAcceptance(host.Tenant, engagement))).Value!
            .Assignments.Single();
        var leadWall = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.CanonicalUser, lead.UserId));
        Assert.Equal("attest", leadWall.Practice);
        Assert.NotNull((await PracticeCommitmentHistory.ReadAsync(host.Scope.ServiceProvider.GetRequiredService<IDomainEventReader>(), leadWall, TestContext.Current.CancellationToken)).Commitments.SingleOrDefault(value => value.Operation.RootOperationId == accepted));
        var user = await host.HydrateAsync(new PracticeIndependenceCommitment(host.Tenant,
            PracticeSubjectKind.CanonicalUser, assignee.UserId));
        Assert.Null(user.Practice);
        Assert.False((await host.HydrateAsync(new ClientServiceIndependence(host.Tenant))).Uses.HasActiveUse);
    }

    static AssignServiceEngagementStaff Assign(IndependenceHost host, Uuid engagement, FirmStaffMemberView assignee,
        long revision) => new(Uuid.CreateVersion4(), host.Tenant, engagement, assignee.StaffMemberId, revision, Today);
}
