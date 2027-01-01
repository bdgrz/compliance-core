using System.Diagnostics;
using Badger.Tests.E2E;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Badger.Execution.Persistence;
using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Rules;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Reactors;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.Features.Tenants.Tests;

public sealed class TenantInvitationReactorTests
{
    readonly IImmutableContentStore _content = new FitzKvImmutableContentStore(
        new PersistenceKvClient(new InMemoryKvClient()));

    static TenantInvitationAccepted Accepted(Uuid tenantId, Uuid userId, string email, string affiliation,
        bool administrator = false, Uuid? invitationId = null, ImmutableContentRef? scope = null,
        DateOnly? guestExpiresOn = null, DateTimeOffset? acceptedAt = null, Uuid invitedBy = default,
        string? display = null, string? role = null)
    {
        var id = invitationId ?? Uuid.CreateVersion4();
        var invitation = new TenantInvitation(tenantId, id);
        return new TenantInvitationAccepted(tenantId, id, userId, email, affiliation, administrator, role, scope,
            guestExpiresOn, acceptedAt ?? TenantInvitationFacts.At, invitedBy == Uuid.Empty ? Uuid.CreateVersion4() : invitedBy,
            display, TenantInvitationFacts.Provenance(invitation, TenantInvitationIds.AcceptanceOf(id),
                "AcceptTenantInvitation"), null);
    }

    [Fact]
    public async Task ShouldRetainProgramCapAndAssignViewerTeamGivenGuestAcceptsInvitation()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var invitedBy = Uuid.CreateVersion4();
        var invitationId = Uuid.CreateVersion4();
        var programIds = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4() };
        var scope = await _content.WriteJsonAsync(tenantId.ToString(), Uuid.CreateVersion4(), AcceptTenantInvitationHandler.GuestScopeSchema, (IReadOnlyList<Uuid>)programIds, ct: TestContext.Current.CancellationToken);
        var scenario = new ReactorScenario().Given(Accepted(tenantId, userId, "guest@example.com", "guest",
            invitationId: invitationId, scope: scope, guestExpiresOn: new DateOnly(2026, 11, 30),
            acceptedAt: new DateTimeOffset(2026, 10, 18, 12, 0, 0, TimeSpan.Zero), invitedBy: invitedBy,
            display: "Org Admin"));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance);

        // Act
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Assert
        var registration = Assert.Single(TypedReactionBus.Sent(scenario).OfType<RegisterMember>());
        Assert.Equal("guest", registration.Affiliation);
        Assert.Equal(new DateOnly(2026, 11, 30), registration.MembershipExpiresOn);
        Assert.NotNull(registration.ProgramIds);
        Assert.True(programIds.ToHashSet().SetEquals(registration.ProgramIds));
        var viewer = Assert.Single(TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>());
        Assert.Equal(tenantId, viewer.TenantId);
        Assert.Equal(BuiltInRbac.ViewersTeamId(tenantId), viewer.TeamId);
        Assert.Equal(RbacIds.Member(tenantId, userId), viewer.MemberId);
        Assert.Equal(registration.CommandId, viewer.MemberEpisodeId);
        Assert.Empty(TypedReactionBus.Sent(scenario).OfType<ProvisionGuestProgramAccess>());
        Assert.Empty(TypedReactionBus.Sent(scenario).OfType<ActivateTenant>());
    }

    [Fact]
    public async Task ShouldBindTeamAssignmentToTheRegisteredEpisodeGivenAcceptedInvitation()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(Accepted(tenantId, userId, "member@example.com", "client_personnel",
            role: BuiltInRbac.ComplianceManagementRole));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance);

        // Act
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);

        // Assert
        var registration = Assert.Single(TypedReactionBus.Sent(scenario).OfType<RegisterMember>());
        var assignment = Assert.Single(TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>());
        Assert.Equal(registration.CommandId, assignment.MemberEpisodeId);
        Assert.Equal(BuiltInRbac.TeamIdForRole(tenantId, BuiltInRbac.ComplianceManagementRole), assignment.TeamId);
        Assert.Equal(RbacIds.Member(tenantId, userId), assignment.MemberId);
    }

    [Fact]
    public async Task ShouldAdmitAdministratorsTeamAssignmentToTheCurrentEpisodeGivenAlreadyLiveMember()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, Uuid.CreateVersion4(), "admin@example.com", "client_personnel", true))
            .RespondTo<RegisterMember>(Result.Failure(Member.LiveEpisodeConflict));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance);

        // Act
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);

        // Assert
        var assignment = Assert.Single(TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>());
        Assert.Equal(BuiltInRbac.AdministratorsTeamId(tenantId), assignment.TeamId);
        Assert.Equal(Uuid.Empty, assignment.MemberEpisodeId);
    }

    [Fact]
    public async Task ShouldCompleteActivationWithoutReplayingReactionGivenTransientProjectionLag()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, userId, "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator is still being provisioned.", isTransient: true)));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            NullLogger<TenantInvitationReactor>.Instance);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Act
        var running = scenario.RunAsync(reactor, deadline.Token);
        while (!TypedReactionBus.Sent(scenario).Any(request => request is ActivateTenant) &&
               !running.IsCompleted)
            await Task.Delay(10, deadline.Token);
        var identity = new CheckpointIdentity(nameof(TenantInvitationReactor), EventStreamPattern.ForTenant());
        var beforeRecovery = await checkpoints.LoadAsync(identity, deadline.Token);
        TypedReactionBus.Succeed<ActivateTenant>(scenario);
        var remainedPending = !running.IsCompleted;
        if (remainedPending)
            await running;
        var afterRecovery = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(remainedPending, "A transient conflict must keep the reactor active for recovery.");
        Assert.Equal(ProjectionCheckpoint.Start, beforeRecovery);
        Assert.NotEqual(ProjectionCheckpoint.Start, afterRecovery);
        Assert.Equal(2, TypedReactionBus.Sent(scenario).Count(request => request is ActivateTenant));
    }

    [Fact]
    public async Task ShouldReplayActivationAfterWorkerCancellationGivenTransientProjectionLag()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, userId, "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator is still being provisioned.", isTransient: true)));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            NullLogger<TenantInvitationReactor>.Instance);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Act
        var running = scenario.RunAsync(reactor, cancellation.Token);
        while (!TypedReactionBus.Sent(scenario).Any(request => request is ActivateTenant) &&
               !running.IsCompleted)
            await Task.Delay(10, cancellation.Token);
        var identity = new CheckpointIdentity(nameof(TenantInvitationReactor), EventStreamPattern.ForTenant());
        cancellation.Cancel();
        var canceled = await Record.ExceptionAsync(() => running);
        var checkpointAfterCancellation = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        TypedReactionBus.Succeed<ActivateTenant>(scenario);
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);
        var checkpointAfterReplay = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(canceled);
        Assert.Equal(ProjectionCheckpoint.Start, checkpointAfterCancellation);
        Assert.NotEqual(ProjectionCheckpoint.Start, checkpointAfterReplay);
        Assert.Equal(2, TypedReactionBus.Sent(scenario).Count(request => request is ActivateTenant));
    }

    [Fact]
    public async Task ShouldDeferTransientActivationToDurableReplayGivenExtendedProjectionLag()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, userId, "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator is still being provisioned.", isTransient: true)));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        using var logs = new CapturingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            loggerFactory.CreateLogger<TenantInvitationReactor>());
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(20));

        // Act
        var started = Stopwatch.GetTimestamp();
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(async () =>
            await scenario.RunAsync(reactor, deadline.Token));
        var elapsed = Stopwatch.GetElapsedTime(started);
        var identity = new CheckpointIdentity(nameof(TenantInvitationReactor), EventStreamPattern.ForTenant());
        var checkpointBeforeReplay = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        TypedReactionBus.Succeed<ActivateTenant>(scenario);
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);
        var checkpointAfterReplay = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(Assert.IsType<RequestError>(failure.Error).IsTransient);
        Assert.Null(failure.InnerException);
        Assert.True(elapsed >= TimeSpan.FromSeconds(8),
            "A transient activation must retry for the bounded local window before durable replay.");
        Assert.Equal(ProjectionCheckpoint.Start, checkpointBeforeReplay);
        Assert.NotEqual(ProjectionCheckpoint.Start, checkpointAfterReplay);
        Assert.True(TypedReactionBus.Sent(scenario).Count(request => request is ActivateTenant) > 1);
        Assert.Contains(logs.Records, record => record.EventName == "LogActivationDeferred" &&
            string.Equals(record.Value("TenantId")?.ToString(), tenantId.ToString(),
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task ShouldContinueWithTeamAssignmentGivenAcceptedInvitationForAlreadyLiveMember()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, userId, "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<RegisterMember>(Result.Failure(Member.LiveEpisodeConflict));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            NullLogger<TenantInvitationReactor>.Instance);

        // Act
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(TypedReactionBus.Sent(scenario).OfType<RegisterMember>());
        var assignment = Assert.Single(TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>());
        Assert.Equal(BuiltInRbac.AdministratorsTeamId(tenantId), assignment.TeamId);
    }

    [Fact]
    public async Task ShouldReuseAssignmentOperationIdGivenReplayedInvitationAcceptance()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, Uuid.CreateVersion4(), "admin@example.com",
                "client_personnel", administrator: true));

        // Act
        await scenario.RunAsync(new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance), ct: TestContext.Current.CancellationToken);
        await scenario.RunAsync(new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance), ct: TestContext.Current.CancellationToken);

        // Assert
        var assignments = TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>().ToArray();
        Assert.Equal(2, assignments.Length);
        Assert.Equal(assignments[0], assignments[1]);
        Assert.NotEqual(Uuid.Empty, assignments[0].OperationId);
    }

    [Fact]
    public async Task ShouldContinueWithActivationGivenAdministratorAlreadyOnTeam()
    {
        // Arrange
        var scenario = new ReactorScenario()
            .Given(Accepted(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "admin@example.com",
                "client_personnel", administrator: true));
        TypedReactionBus.FailWith<AssignTeamMember>(scenario, TeamMember.AlreadyAssignedConflict);
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance);

        // Act
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Single(TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>());
        Assert.Single(TypedReactionBus.Sent(scenario).OfType<ActivateTenant>());
    }

    [Fact]
    public async Task ShouldFailReactionGivenAssignmentConflictOtherThanAlreadyAssigned()
    {
        // Arrange
        var scenario = new ReactorScenario()
            .Given(Accepted(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "admin@example.com",
                "client_personnel", administrator: true));
        TypedReactionBus.FailWith<AssignTeamMember>(scenario, new RequestError(RequestErrorKind.Conflict,
            "The team assignment changed since it was read.", false));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance);

        // Act
        var failure = await Record.ExceptionAsync(async () => await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken));

        // Assert
        var processorFailure = Assert.IsType<ProcessorFailureException>(failure);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(processorFailure.Error).Kind);
        Assert.Null(processorFailure.InnerException);
        Assert.Empty(TypedReactionBus.Sent(scenario).OfType<ActivateTenant>());
    }

    [Fact]
    public async Task ShouldFailReactionGivenRegistrationConflictOtherThanLiveEpisode()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, Uuid.CreateVersion4(), "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<RegisterMember>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Membership authority cleanup must finish before a new invitation can take effect.", false)));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            NullLogger<TenantInvitationReactor>.Instance);

        // Act
        var failure = await Record.ExceptionAsync(async () => await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken));

        // Assert
        var processorFailure = Assert.IsType<ProcessorFailureException>(failure);
        Assert.Equal(RequestErrorKind.Conflict, Assert.IsType<RequestError>(processorFailure.Error).Kind);
        Assert.Null(processorFailure.InnerException);
        Assert.Empty(TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>());
    }

    [Fact]
    public async Task ShouldStopRetryingActivationGivenPermanentFailure()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, userId, "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Membership and permission projections are not ready.")));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            NullLogger<TenantInvitationReactor>.Instance);

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(async () => await scenario.RunAsync(reactor, TestContext.Current.CancellationToken));
        var identity = new CheckpointIdentity(nameof(TenantInvitationReactor), EventStreamPattern.ForTenant());
        var firstPassAttempts = TypedReactionBus.Sent(scenario).Count(request => request is ActivateTenant);
        var checkpointAfterFailure = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        TypedReactionBus.Succeed<ActivateTenant>(scenario);
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);
        var checkpointAfterReplay = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(Assert.IsType<RequestError>(failure.Error).IsTransient);
        Assert.Null(failure.InnerException);
        Assert.Equal(1, firstPassAttempts);
        Assert.Equal(ProjectionCheckpoint.Start, checkpointAfterFailure);
        Assert.NotEqual(ProjectionCheckpoint.Start, checkpointAfterReplay);
        Assert.Equal(2, TypedReactionBus.Sent(scenario).Count(request => request is RegisterMember));
        Assert.Single(TypedReactionBus.Sent(scenario).OfType<RegisterMember>().Select(request => request.CommandId).Distinct());
        Assert.Equal(2, TypedReactionBus.Sent(scenario).Count(request => request is AssignTeamMember));
        Assert.Equal(2, TypedReactionBus.Sent(scenario).Count(request => request is ActivateTenant));
    }
    [Fact]
    public async Task ShouldAbandonActivationObservablyGivenPermanentFailureBudgetExhausted()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var userId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, userId, "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator must be client personnel.")));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        using var logs = new CapturingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(logs));
        var policy = new TenantActivationPolicy(TimeSpan.FromMilliseconds(50), permanentFailureLimit: 3);
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content,
            loggerFactory.CreateLogger<TenantInvitationReactor>(), policy);

        // Act
        var firstFailure = await Assert.ThrowsAsync<ProcessorFailureException>(async () => await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken));
        var identity = new CheckpointIdentity(nameof(TenantInvitationReactor), EventStreamPattern.ForTenant());
        var secondFailure = await Assert.ThrowsAsync<ProcessorFailureException>(async () => await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken));
        var checkpointBeforeBudget = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);
        await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken);
        var checkpointAfterBudget = await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(Assert.IsType<RequestError>(firstFailure.Error).IsTransient);
        Assert.False(Assert.IsType<RequestError>(secondFailure.Error).IsTransient);
        Assert.Null(firstFailure.InnerException);
        Assert.Null(secondFailure.InnerException);
        Assert.Equal(ProjectionCheckpoint.Start, checkpointBeforeBudget);
        Assert.NotEqual(ProjectionCheckpoint.Start, checkpointAfterBudget);
        Assert.Equal(3, TypedReactionBus.Sent(scenario).Count(request => request is ActivateTenant));
        Assert.Contains(logs.Records, record => record.EventName == "LogActivationAbandoned" &&
            record.Level == LogLevel.Error &&
            string.Equals(record.Value("TenantId")?.ToString(), tenantId.ToString(),
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task ShouldReturnTransientActivationToDurableReplayGivenConfiguredLocalWindow()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .Given(Accepted(tenantId, Uuid.CreateVersion4(), "admin@example.com",
                "client_personnel", administrator: true))
            .RespondTo<ActivateTenant>(Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The first administrator is still being provisioned.", isTransient: true)));
        var reactor = new TenantInvitationReactor(TypedReactionBus.For(scenario), _content, NullLogger<TenantInvitationReactor>.Instance,
            new TenantActivationPolicy(TimeSpan.FromMilliseconds(100), permanentFailureLimit: 1));

        // Act
        var started = Stopwatch.GetTimestamp();
        var failures = 0;
        for (var pass = 0; pass < 30; pass++)
        {
            if (await Record.ExceptionAsync(async () => await scenario.RunAsync(reactor, ct: TestContext.Current.CancellationToken)) is
                ProcessorFailureException { Error: { IsTransient: true }, InnerException: null })
                failures++;
        }
        var elapsed = Stopwatch.GetElapsedTime(started);

        // Assert
        Assert.Equal(30, failures);
        Assert.True(elapsed < TimeSpan.FromSeconds(20), $"Thirty short passes took {elapsed}.");
    }

    [Fact]
    public void ShouldNotFaultWorkerHostGivenActivationWorkloadRegistrations()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
                ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=postgres;Username=root;Password=test;SSL Mode=Disable",
            })
            .Build();

        // Act
        services.AddCompliance(configuration).AddWorkers();
        var registrations = services
            .Where(descriptor => descriptor.ServiceType == typeof(WorkloadRegistration))
            .Select(descriptor => (WorkloadRegistration)descriptor.ImplementationInstance!)
            .Where(registration => registration.Name is "TenantInvitation" or "TenantSelfServiceActivationV2" or "TenantSlugActivationV1")
            .ToArray();

        // Assert
        Assert.Equal(3, registrations.Length);
        Assert.All(registrations, registration =>
            Assert.Equal(TenantActivationPolicy.WorkloadFailureAttemptLimit, registration.FailureAttemptLimit));
        Assert.Equal(int.MaxValue, TenantActivationPolicy.WorkloadFailureAttemptLimit);
    }
}
