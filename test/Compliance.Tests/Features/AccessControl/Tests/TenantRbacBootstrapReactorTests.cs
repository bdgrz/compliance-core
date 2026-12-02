using System.Security.Claims;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.AccessControl.Services;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Readiness.Models;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Models;
using Bdgrz.Compliance.Features.Tenants.Models;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessReviews.Tests;
using Bdgrz.Compliance.Tests.Features.Applications.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.AuditorRequests.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Changes.Tests;
using Bdgrz.Compliance.Tests.Features.Commitments.Tests;
using Bdgrz.Compliance.Tests.Features.ControlMappings.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Criteria.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Evidence.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Exports.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.MethodologyTemplates.Tests;
using Bdgrz.Compliance.Tests.Features.NativeOperations.Tests;
using Bdgrz.Compliance.Tests.Features.Operations.Tests;
using Bdgrz.Compliance.Tests.Features.Policies.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.Providers.Tests;
using Bdgrz.Compliance.Tests.Features.Readiness.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Risks.Tests;
using Bdgrz.Compliance.Tests.Features.Snapshots.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance.Tests.Features.UserIdentities.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Features.Workforce.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.AccessControl.Handlers;
using Bdgrz.Compliance.Features.AccessControl.Reactors;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
using Bdgrz.Compliance.Features.Tenants.Commands;
using Bdgrz.Compliance.Features.Tenants.Events;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

public sealed class TenantRbacBootstrapReactorTests
{
    [Fact]
    public async Task ShouldBootstrapTheCompleteFixedCatalogGivenTenantRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme"));

        // Act
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);

        // Assert
        var grants = TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>().ToArray();
        Assert.Equal(55, grants.Length);
        Assert.Equal([BuiltInRbac.ComplianceManagementRoleId(tenantId)],
            grants.Where(grant => grant.Permission == Bdgrz.Compliance.Features.Evidence.Services.EvidenceSupportPermissions.Withdraw)
                .Select(grant => grant.RoleId));
        Assert.Equal(new[] { BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.ComplianceParticipationRoleId(tenantId) }.Order(),
            grants.Where(grant => grant.Permission == Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Request)
                .Select(grant => grant.RoleId).Order());
        Assert.Equal(new[] { BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.TenantAdministrationRoleId(tenantId) }.Order(),
            grants.Where(grant => grant.Permission == Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Review)
                .Select(grant => grant.RoleId).Order());
        Assert.Equal([BuiltInRbac.ComplianceManagementRoleId(tenantId)],
            grants.Where(grant => grant.Permission == Bdgrz.Compliance.Features.Remediation.Contracts.CorrectiveActionPermissions.Cancel)
                .Select(grant => grant.RoleId));
        foreach (var permission in new[]
                 {
                     Bdgrz.Compliance.Features.Remediation.Contracts.CorrectiveActionPermissions.Change,
                     Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Manage,
                     Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Review,
                 })
            Assert.Equal([BuiltInRbac.ComplianceManagementRoleId(tenantId)],
                grants.Where(grant => grant.Permission == permission).Select(grant => grant.RoleId));
        Assert.Equal(new[] { BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.ComplianceParticipationRoleId(tenantId) }.Order(),
            grants.Where(grant => grant.Permission == Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Record)
                .Select(grant => grant.RoleId).Order());
        Assert.Equal(55, grants.Select(grant => (grant.RoleId, grant.Permission)).Distinct().Count());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<DefineRole>().Count());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<DefineTeam>().Count());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<AssignTeamRole>().Count());
        Assert.DoesNotContain(TypedReactionBus.Sent(scenario), request => request is RenameRole);
        Assert.All(grants, grant =>
        {
            Assert.Equal(tenantId, grant.TenantId);
            Assert.NotEqual(Uuid.Empty, grant.OperationId);
            Assert.Equal(0UL, grant.ExpectedRevision);
        });
        Assert.Equal(55, grants.Select(grant => grant.OperationId).Distinct().Count());
        AssertPermissions(grants, BuiltInRbac.TenantAdministrationRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.TenantRbacManage, RbacPermissions.ProgramManage, "policies.approve",
            RbacPermissions.ApplicationInventoryManage, RbacPermissions.ApplicationRestrictedRead,
            RbacPermissions.ComplianceRecordRestrictedRead, RbacPermissions.ComplianceRecordRestrictedWrite,
            RbacPermissions.TechnologyInventoryManage, RbacPermissions.TechnologyInventoryRestrictedRead,
            RbacPermissions.ProviderInventoryManage, RbacPermissions.WorkforceManage, RbacPermissions.AccessReviewManage,
            FieldClasses.WorkforcePersonalDetails.ReadPermission, FieldClasses.WorkforceManagerChain.ReadPermission,
            RbacPermissions.ApplicationImportStage, RbacPermissions.EvidenceRedactionPrepare,
            Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Review);
        AssertPermissions(grants, BuiltInRbac.ComplianceManagementRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.ProgramManage, "policies.approve",
            RbacPermissions.ApplicationInventoryManage, RbacPermissions.ApplicationRestrictedRead,
            RbacPermissions.ComplianceRecordRestrictedRead, RbacPermissions.ComplianceRecordRestrictedWrite,
            RbacPermissions.TechnologyInventoryManage, RbacPermissions.TechnologyInventoryRestrictedRead,
            RbacPermissions.ProviderInventoryManage, RbacPermissions.WorkforceManage, RbacPermissions.AccessReviewManage,
            FieldClasses.WorkforcePersonalDetails.ReadPermission, RbacPermissions.ApplicationImportStage,
            RbacPermissions.EvidenceRedactionPrepare, RbacPermissions.EvidenceRedactionApprove,
            FieldClasses.WorkforceManagerChain.ReadPermission,
            Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Request,
            Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Review,
            Bdgrz.Compliance.Features.Remediation.Contracts.CorrectiveActionPermissions.Cancel,
            Bdgrz.Compliance.Features.Remediation.Contracts.CorrectiveActionPermissions.Change,
            Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Record,
            Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Manage,
            Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Review,
            Bdgrz.Compliance.Features.Evidence.Services.EvidenceSupportPermissions.Withdraw,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingAnalysisPermissions.Revise,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingClosurePermissions.Propose,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingClosurePermissions.Review,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingClosurePermissions.Reopen);
        AssertPermissions(grants, BuiltInRbac.ComplianceParticipationRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.ApplicationImportStage, RbacPermissions.EvidenceRedactionPrepare,
            Bdgrz.Compliance.Features.Remediation.Contracts.WaiverPermissions.Request,
            Bdgrz.Compliance.Features.Workforce.Services.ServiceIdentityPermissions.Record,
            Bdgrz.Compliance.Features.Remediation.Contracts.FindingAnalysisPermissions.Revise);
        AssertPermissions(grants, BuiltInRbac.ViewerRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.EvidenceArtifactRead);
    }

    [Fact]
    public async Task ShouldReuseRegistrationCommandIdGivenReplayedTenantRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC",
                CreatorIsAdministrator: true, ActivationRequired: true));

        // Act
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);

        // Assert
        var registrations = TypedReactionBus.Sent(scenario).OfType<RegisterMember>().ToArray();
        Assert.Equal(2, registrations.Length);
        Assert.Equal(registrations[0], registrations[1]);
        Assert.NotEqual(Uuid.Empty, registrations[0].CommandId);
    }

    [Fact]
    public async Task ShouldReuseAssignmentOperationIdGivenReplayedTenantRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC",
                CreatorIsAdministrator: true, ActivationRequired: true));

        // Act
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);

        // Assert
        var assignments = TypedReactionBus.Sent(scenario).OfType<AssignTeamMember>().ToArray();
        Assert.Equal(2, assignments.Length);
        Assert.Equal(assignments[0], assignments[1]);
        Assert.NotEqual(Uuid.Empty, assignments[0].OperationId);
    }

    [Fact]
    public async Task ShouldProvisionCreatorAuthorityBeforeActivationGivenTenantRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var creatorId = Uuid.CreateVersion4();
        var adminTeamId = BuiltInRbac.AdministratorsTeamId(tenantId);
        var adminRoleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var memberId = RbacIds.Member(tenantId, creatorId);
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, creatorId, "Acme", "acme",
                "Acme LLC", CreatorIsAdministrator: true, ActivationRequired: true));

        // Act
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);

        // Assert
        var commands = TypedReactionBus.Sent(scenario).ToList();
        var activationTrigger = commands.FindIndex(request => request is AssignTeamMember assignment &&
            assignment.TeamId == adminTeamId && assignment.MemberId == memberId);
        Assert.True(activationTrigger > 0);
        var prior = commands.Take(activationTrigger).ToArray();
        Assert.Contains(new DefineRole(tenantId, adminRoleId, BuiltInRbac.TenantAdministrationRoleName), prior);
        Assert.Contains(new DefineTeam(tenantId, adminTeamId, BuiltInRbac.AdministratorsTeamName), prior);
        Assert.Contains(prior, request => request is RegisterMember registration &&
            registration.TenantId == tenantId && registration.UserId == creatorId &&
            registration.CommandId != Uuid.Empty);
        Assert.Contains(prior, request => request is AssignTeamRole assignment &&
            assignment.TenantId == tenantId && assignment.TeamId == adminTeamId && assignment.RoleId == adminRoleId &&
            assignment.OperationId != Uuid.Empty && assignment.ExpectedRevision == 0);
        AssertPermissions(prior.OfType<AssignRolePermission>().ToArray(), adminRoleId,
            RbacPermissions.TenantAccess, RbacPermissions.TenantRbacManage, RbacPermissions.ProgramManage);
        Assert.DoesNotContain(prior, request => request is DefineRole role && role.RoleId != adminRoleId);
        Assert.DoesNotContain(commands, request => request is ActivateTenant);
    }

    [Fact]
    public async Task ShouldPreserveInvitationBootstrapGivenAnInvitedFirstAdministrator()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC", "admin@example.com"));

        // Act
        await scenario.RunAsync(new TenantRbacBootstrapReactor(
            new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario)), TestContext.Current.CancellationToken);

        // Assert
        AssertGrantCatalog(tenantId, TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>());
        Assert.DoesNotContain(TypedReactionBus.Sent(scenario), request => request is RegisterMember or AssignTeamMember or ActivateTenant);
    }

    [Fact]
    public async Task ShouldRepeatTheSamePermissionOperationsGivenSourceReplay()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme"));
        var reactor = new TenantRbacBootstrapReactor(new InMemoryProjectionCheckpointStore(), TypedReactionBus.For(scenario));
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);
        var first = TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>().ToArray();

        // Act
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(first, TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>().Skip(first.Length));
    }

    [Theory]
    [InlineData(RequestErrorKind.Conflict)]
    [InlineData(RequestErrorKind.Validation)]
    public async Task ShouldRetainTheSourceCheckpointGivenAnUnacceptedGrant(RequestErrorKind kind)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .RespondTo<AssignRolePermission>(Result.Failure(new RequestError(kind, "Not accepted.")));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantRbacBootstrapReactor(checkpoints, TypedReactionBus.For(scenario));
        var runner = new CheckpointReactorTestRunner(await BootstrapSourceAsync(tenantId), checkpoints);

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => runner.RunAsync(reactor));

        // Assert
        Assert.Equal(kind, Assert.IsType<RequestError>(failure.Error).Kind);
        Assert.Null(failure.InnerException);
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
        Assert.DoesNotContain(TypedReactionBus.Sent(scenario), request => request is AssignTeamMember);
    }

    [Theory]
    [InlineData(typeof(DefineRole))]
    [InlineData(typeof(DefineTeam))]
    public async Task ShouldContinueGivenABuiltInDefinitionThatConflictsWithAcceptedContent(Type definition)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme"));
        _ = definition == typeof(DefineRole)
            ? scenario.RespondTo<DefineRole>(Result.Failure(new RequestError(RequestErrorKind.Conflict, "Changed.")))
            : scenario.RespondTo<DefineTeam>(Result.Failure(new RequestError(RequestErrorKind.Conflict, "Changed.")));
        var reactor = new TenantRbacBootstrapReactor(new InMemoryProjectionCheckpointStore(),
            TypedReactionBus.For(scenario));

        // Act
        await scenario.RunAsync(reactor, TestContext.Current.CancellationToken);

        // Assert
        AssertGrantCatalog(tenantId, TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<DefineRole>().Count());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<DefineTeam>().Count());
    }

    [Fact]
    public async Task ShouldRetainTheSourceCheckpointGivenAnInvalidBuiltInDefinition()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario()
            .RespondTo<DefineTeam>(Result.Failure(new RequestError(RequestErrorKind.Validation, "Invalid.")));
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantRbacBootstrapReactor(checkpoints, TypedReactionBus.For(scenario));
        var runner = new CheckpointReactorTestRunner(await BootstrapSourceAsync(tenantId), checkpoints);

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => runner.RunAsync(reactor));

        // Assert
        Assert.Null(failure.InnerException);
        Assert.Equal(RequestErrorKind.Validation, failure.Error!.Kind);
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
    }

    public static TheoryData<int> GrantCommitBoundaries()
    {
        var positions = new TheoryData<int>();
        var tenantId = Uuid.Parse("00000000-0000-4000-8000-000000000001",
            System.Globalization.CultureInfo.InvariantCulture);
        foreach (var position in Enumerable.Range(1, BuiltInRolePermissions.Create(tenantId).Count()))
            positions.Add(position);
        return positions;
    }

    [Theory]
    [MemberData(nameof(GrantCommitBoundaries))]
    public async Task ShouldFinishWithoutChangingBuiltInPermissionsGivenAnUnknownGrantAppendOutcome(int interruption)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        await using var provider = BootstrapServices();
        await using var scope = provider.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var bus = new InterruptedBus(inner, interruption);
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantRbacBootstrapReactor(checkpoints, bus);
        var runner = new CheckpointReactorTestRunner(await BootstrapSourceAsync(tenantId, separateAdministrator: true), checkpoints);
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => runner.RunAsync(reactor));
        Assert.IsType<IOException>(failure.InnerException);
        Assert.Null(failure.Error);
        var interrupted = bus.Grants[^1];
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
        var removal = await inner.SendAsync(new RemoveRolePermission(tenantId, interrupted.RoleId,
            interrupted.Permission, 1), RequestActor.System, TestContext.Current.CancellationToken);
        var standingAdminPermission = interrupted.RoleId == BuiltInRbac.TenantAdministrationRoleId(tenantId) &&
            interrupted.Permission is RbacPermissions.TenantAccess or RbacPermissions.TenantRbacManage;
        Assert.Equal(standingAdminPermission ? RequestErrorKind.Conflict : RequestErrorKind.Forbidden, removal.Error?.Kind);

        // Act
        await runner.RunAsync(reactor);
        Assert.NotEqual(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
        await runner.RewindAsync(reactor);
        await runner.RunAsync(reactor);

        // Assert
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var grants = bus.Grants.Distinct().ToArray();
        AssertGrantCatalog(tenantId, grants);
        foreach (var grant in grants)
        {
            var owner = await reader.HydrateAsync(new RolePermission(tenantId, grant.RoleId, grant.Permission), TestContext.Current.CancellationToken);
            Assert.True(owner.IsAssigned);
            Assert.Equal(1UL, owner.Version);
            Assert.Equal(grant.OperationId, owner.AssignmentId);
        }
        Assert.All(bus.Identities, identity => Assert.Equal(identity.Typed, identity.Metadata));
        Assert.NotEqual(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ShouldRegisterOneCompleteBootstrapGivenApplicationComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        }).Build();

        // Act
        _ = services.AddCompliance(configuration);
        var workloads = services.Where(descriptor => descriptor.ServiceType == typeof(WorkloadRegistration))
            .Select(descriptor => (WorkloadRegistration)descriptor.ImplementationInstance!).ToArray();

        // Assert
        Assert.Equal(WorkloadScope.Global,
            Assert.Single(workloads, workload => workload.ComponentType == typeof(TenantRbacBootstrapReactor)).Scope);
        Assert.DoesNotContain(workloads, workload => workload.Name.Contains("GrantBackfill", StringComparison.Ordinal) ||
            workload.Name is "BuiltInRoleCatalogV1" or "EvidenceRedactionPermissionsV1" or "EvidenceArtifactReadPermissionV1");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task ShouldFinishWithoutRestoringRemovedTeamRolesGivenAnUnknownLinkAppendOutcome(int interruption)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        await using var provider = BootstrapServices();
        await using var scope = provider.CreateAsyncScope();
        var inner = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var bus = new InterruptedBus(inner, interruption, interruptRoleLinks: true);
        var checkpoints = new InMemoryProjectionCheckpointStore();
        var reactor = new TenantRbacBootstrapReactor(checkpoints, bus);
        var runner = new CheckpointReactorTestRunner(await BootstrapSourceAsync(tenantId, separateAdministrator: true), checkpoints);
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() => runner.RunAsync(reactor));
        Assert.IsType<IOException>(failure.InnerException);
        Assert.Null(failure.Error);
        var interrupted = bus.RoleGrants[^1];
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
        var removed = interrupted.TeamId != BuiltInRbac.AdministratorsTeamId(tenantId);
        if (removed)
            Assert.True((await inner.SendAsync(new RemoveTeamRole(tenantId, interrupted.TeamId, interrupted.RoleId,
                1), RequestActor.System, TestContext.Current.CancellationToken)).IsSuccess);

        // Act
        await runner.RunAsync(reactor);
        Assert.NotEqual(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
        await runner.RewindAsync(reactor);
        await runner.RunAsync(reactor);

        // Assert
        var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        var grants = bus.RoleGrants.Distinct().ToArray();
        Assert.Equal(4, grants.Length);
        foreach (var grant in grants)
        {
            var owner = await reader.HydrateAsync(new TeamRole(tenantId, grant.TeamId, grant.RoleId), TestContext.Current.CancellationToken);
            var isRemoved = removed && grant == interrupted;
            Assert.Equal(!isRemoved, owner.IsAssigned);
            Assert.Equal(isRemoved ? 2UL : 1UL, owner.Version);
            Assert.Equal(isRemoved ? null : (Uuid?)grant.OperationId, owner.AssignmentId);
        }
        Assert.All(bus.Identities, identity => Assert.Equal(identity.Typed, identity.Metadata));
        AssertGrantCatalog(tenantId, bus.Grants.Distinct());
        Assert.NotEqual(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(new CheckpointIdentity(reactor.Name, reactor.Pattern), TestContext.Current.CancellationToken));
    }

    static async Task<InMemoryEventStore> BootstrapSourceAsync(Uuid tenantId, bool separateAdministrator = false)
    {
        var events = new InMemoryEventStore();
        var registered = DomainEventSeed.Attach(new TenantRegistered(tenantId, Uuid.CreateVersion4(),
            "Acme", "acme", separateAdministrator ? "Acme LLC" : null,
            separateAdministrator ? "admin@example.com" : null), tenantId, 1);
        await events.AppendAsync(new EventStreamAddress("bdgrz", "tenants", tenantId.ToString()), 0, [registered]);
        return events;
    }

    static ServiceProvider BootstrapServices() => RbacManagementServices.Build(allowed: true, portia => portia
        .AddRequestHandler<DefineRoleHandler>().AddRequestHandler<DefineTeamHandler>()
        .AddRequestHandler<AssignTeamRoleHandler>().AddRequestHandler<AssignRolePermissionHandler>()
        .AddRequestHandler<RemoveRolePermissionHandler>().AddRequestHandler<RemoveTeamRoleHandler>());

    static void AssertPermissions(IReadOnlyList<AssignRolePermission> grants, Uuid roleId, params string[] expected) =>
        Assert.Equal(expected.Order(StringComparer.Ordinal),
            grants.Where(grant => grant.RoleId == roleId).Select(grant => grant.Permission).Order(StringComparer.Ordinal));

    static void AssertGrantCatalog(Uuid tenantId, IEnumerable<AssignRolePermission> grants) =>
        Assert.Equal(BuiltInRolePermissions.Create(tenantId)
                .Select(grant => (grant.RoleId, grant.Permission)).OrderBy(grant => grant.RoleId)
                .ThenBy(grant => grant.Permission, StringComparer.Ordinal),
            grants.Select(grant => (grant.RoleId, grant.Permission)).OrderBy(grant => grant.RoleId)
                .ThenBy(grant => grant.Permission, StringComparer.Ordinal));

    sealed class InterruptedBus(IRequestBus inner, int interruption, bool interruptRoleLinks = false) : IRequestBus
    {
        public List<AssignRolePermission> Grants { get; } = [];
        public List<AssignTeamRole> RoleGrants { get; } = [];
        public List<(Uuid Typed, Uuid Metadata)> Identities { get; } = [];
        public RequestDispatchContext CreateContext(ClaimsPrincipal actor, RequestMetadata? metadata = null) =>
            inner.CreateContext(actor, metadata);
        public ValueTask<Result> AuthorizeAsync(IRequestBase request, RequestDispatchContext context,
            CancellationToken ct = default) => inner.AuthorizeAsync(request, context, ct);
        public async ValueTask<Result> DispatchAsync(IRequest request, RequestDispatchContext context,
            CancellationToken ct = default)
        {
            var result = await inner.DispatchAsync(request, context, ct);
            if (request is AssignRolePermission grant)
            {
                Grants.Add(grant);
                Identities.Add((grant.OperationId, context.RequestId));
                if (!interruptRoleLinks && Grants.Count == interruption)
                    throw new IOException("Interrupted after the owner committed and before checkpointing.");
            }
            if (request is AssignTeamRole roleGrant)
            {
                RoleGrants.Add(roleGrant);
                Identities.Add((roleGrant.OperationId, context.RequestId));
                if (interruptRoleLinks && RoleGrants.Count == interruption)
                    throw new IOException("Interrupted after the team role committed and before checkpointing.");
            }
            return result;
        }
        public ValueTask<Result<TOut>> DispatchAsync<TOut>(IRequest<TOut> request, RequestDispatchContext context,
            CancellationToken ct = default) => inner.DispatchAsync(request, context, ct);
        public IAsyncEnumerable<TOut> DispatchStreamAsync<TOut>(IStreamRequest<TOut> request, RequestDispatchContext context,
            CancellationToken ct = default) => inner.DispatchStreamAsync(request, context, ct);
    }
}
