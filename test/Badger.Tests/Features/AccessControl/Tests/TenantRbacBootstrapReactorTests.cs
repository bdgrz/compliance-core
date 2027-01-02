using System.Security.Claims;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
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
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Handlers;
using Badger.Features.AccessControl.Reactors;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
namespace Badger.Tests.Features.AccessControl.Tests;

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
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);

        // Assert
        var grants = TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>().ToArray();
        Assert.Equal(55, grants.Length);
        Assert.Equal([BuiltInRbac.ComplianceManagementRoleId(tenantId)],
            grants.Where(grant => grant.Permission == Badger.Features.Evidence.Services.EvidenceSupportPermissions.Withdraw)
                .Select(grant => grant.RoleId));
        Assert.Equal(new[] { BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.ComplianceParticipationRoleId(tenantId) }.Order(),
            grants.Where(grant => grant.Permission == Badger.Features.Remediation.Contracts.WaiverPermissions.Request)
                .Select(grant => grant.RoleId).Order());
        Assert.Equal(new[] { BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.TenantAdministrationRoleId(tenantId) }.Order(),
            grants.Where(grant => grant.Permission == Badger.Features.Remediation.Contracts.WaiverPermissions.Review)
                .Select(grant => grant.RoleId).Order());
        Assert.Equal([BuiltInRbac.ComplianceManagementRoleId(tenantId)],
            grants.Where(grant => grant.Permission == Badger.Features.Remediation.Contracts.CorrectiveActionPermissions.Cancel)
                .Select(grant => grant.RoleId));
        foreach (var permission in new[]
                 {
                     Badger.Features.Remediation.Contracts.CorrectiveActionPermissions.Change,
                     Badger.Features.Workforce.Services.ServiceIdentityPermissions.Manage,
                     Badger.Features.Workforce.Services.ServiceIdentityPermissions.Review,
                 })
            Assert.Equal([BuiltInRbac.ComplianceManagementRoleId(tenantId)],
                grants.Where(grant => grant.Permission == permission).Select(grant => grant.RoleId));
        Assert.Equal(new[] { BuiltInRbac.ComplianceManagementRoleId(tenantId), BuiltInRbac.ComplianceParticipationRoleId(tenantId) }.Order(),
            grants.Where(grant => grant.Permission == Badger.Features.Workforce.Services.ServiceIdentityPermissions.Record)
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
            Badger.Features.Remediation.Contracts.WaiverPermissions.Review);
        AssertPermissions(grants, BuiltInRbac.ComplianceManagementRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.ProgramManage, "policies.approve",
            RbacPermissions.ApplicationInventoryManage, RbacPermissions.ApplicationRestrictedRead,
            RbacPermissions.ComplianceRecordRestrictedRead, RbacPermissions.ComplianceRecordRestrictedWrite,
            RbacPermissions.TechnologyInventoryManage, RbacPermissions.TechnologyInventoryRestrictedRead,
            RbacPermissions.ProviderInventoryManage, RbacPermissions.WorkforceManage, RbacPermissions.AccessReviewManage,
            FieldClasses.WorkforcePersonalDetails.ReadPermission, RbacPermissions.ApplicationImportStage,
            RbacPermissions.EvidenceRedactionPrepare, RbacPermissions.EvidenceRedactionApprove,
            FieldClasses.WorkforceManagerChain.ReadPermission,
            Badger.Features.Remediation.Contracts.WaiverPermissions.Request,
            Badger.Features.Remediation.Contracts.WaiverPermissions.Review,
            Badger.Features.Remediation.Contracts.CorrectiveActionPermissions.Cancel,
            Badger.Features.Remediation.Contracts.CorrectiveActionPermissions.Change,
            Badger.Features.Workforce.Services.ServiceIdentityPermissions.Record,
            Badger.Features.Workforce.Services.ServiceIdentityPermissions.Manage,
            Badger.Features.Workforce.Services.ServiceIdentityPermissions.Review,
            Badger.Features.Evidence.Services.EvidenceSupportPermissions.Withdraw,
            Badger.Features.Remediation.Contracts.FindingAnalysisPermissions.Revise,
            Badger.Features.Remediation.Contracts.FindingClosurePermissions.Propose,
            Badger.Features.Remediation.Contracts.FindingClosurePermissions.Review,
            Badger.Features.Remediation.Contracts.FindingClosurePermissions.Reopen);
        AssertPermissions(grants, BuiltInRbac.ComplianceParticipationRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.ApplicationImportStage, RbacPermissions.EvidenceRedactionPrepare,
            Badger.Features.Remediation.Contracts.WaiverPermissions.Request,
            Badger.Features.Workforce.Services.ServiceIdentityPermissions.Record,
            Badger.Features.Remediation.Contracts.FindingAnalysisPermissions.Revise);
        AssertPermissions(grants, BuiltInRbac.ViewerRoleId(tenantId),
            RbacPermissions.TenantAccess, RbacPermissions.EvidenceArtifactRead);
    }

    [Fact]
    public async Task ShouldReuseRegistrationCommandIdGivenReplayedTenantRegistration()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var registered = new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC",
                CreatorIsAdministrator: true, ActivationRequired: true);
        var scenario = new ReactorScenario().Given(registered);

        // Act
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);
        await ReplayAsync(scenario, registered, TestContext.Current.CancellationToken);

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
        var registered = new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme", "Acme LLC",
                CreatorIsAdministrator: true, ActivationRequired: true);
        var scenario = new ReactorScenario().Given(registered);

        // Act
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);
        await ReplayAsync(scenario, registered, TestContext.Current.CancellationToken);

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
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);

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
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);

        // Assert
        AssertGrantCatalog(tenantId, TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>());
        Assert.DoesNotContain(TypedReactionBus.Sent(scenario), request => request is RegisterMember or AssignTeamMember or ActivateTenant);
    }

    [Fact]
    public async Task ShouldRepeatTheSamePermissionOperationsGivenSourceReplay()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var registered = new TenantRegistered(tenantId, Uuid.CreateVersion4(), "Acme", "acme");
        var scenario = new ReactorScenario().Given(registered);
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);
        var first = TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>().ToArray();

        // Act
        await ReplayAsync(scenario, registered, TestContext.Current.CancellationToken);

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
        var scenario = new ReactorScenario();
        TypedReactionBus.FailWith<AssignRolePermission>(scenario, new RequestError(kind, "Not accepted."));
        await using var fixture = CreateProcessorFixture(await BootstrapSourceAsync(tenantId),
            TypedReactionBus.For(scenario));
        var checkpoints = fixture.Services.GetRequiredService<IProjectionCheckpointStore>();
        var identity = BootstrapIdentity;

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken).AsTask());

        // Assert
        Assert.Equal(kind, Assert.IsType<RequestError>(failure.Error).Kind);
        Assert.Null(failure.InnerException);
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(identity, TestContext.Current.CancellationToken));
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
        if (definition == typeof(DefineRole))
            TypedReactionBus.FailWith<DefineRole>(scenario, new RequestError(RequestErrorKind.Conflict, "Changed."));
        else
            TypedReactionBus.FailWith<DefineTeam>(scenario, new RequestError(RequestErrorKind.Conflict, "Changed."));
        // Act
        await RunScenarioAsync(scenario, TestContext.Current.CancellationToken);

        // Assert
        AssertGrantCatalog(tenantId, TypedReactionBus.Sent(scenario).OfType<AssignRolePermission>());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<DefineRole>().Count());
        Assert.Equal(4, TypedReactionBus.Sent(scenario).OfType<DefineTeam>().Count());
    }

    [Theory]
    [InlineData(typeof(DefineRole))]
    [InlineData(typeof(DefineTeam))]
    public async Task ShouldStopForRetryGivenABuiltInDefinitionLosesAnAppendRace(Type definition)
    {
        // Arrange
        var scenario = new ReactorScenario().Given(
            new TenantRegistered(Uuid.CreateVersion4(), Uuid.CreateVersion4(), "Acme", "acme"));
        var race = new RequestError(RequestErrorKind.Conflict, "Another append won.", true);
        if (definition == typeof(DefineRole))
            TypedReactionBus.FailWith<DefineRole>(scenario, race);
        else
            TypedReactionBus.FailWith<DefineTeam>(scenario, race);

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            RunScenarioAsync(scenario, TestContext.Current.CancellationToken));

        // Assert
        Assert.True(failure.Error?.IsTransient);
        Assert.DoesNotContain(TypedReactionBus.Sent(scenario), request => request is AssignTeamRole or AssignRolePermission);
    }

    [Fact]
    public async Task ShouldRetainTheSourceCheckpointGivenAnInvalidBuiltInDefinition()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var scenario = new ReactorScenario();
        TypedReactionBus.FailWith<DefineTeam>(scenario,
            new RequestError(RequestErrorKind.Validation, "Invalid."));
        await using var fixture = CreateProcessorFixture(await BootstrapSourceAsync(tenantId),
            TypedReactionBus.For(scenario));
        var checkpoints = fixture.Services.GetRequiredService<IProjectionCheckpointStore>();

        // Act
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken).AsTask());

        // Assert
        Assert.Null(failure.InnerException);
        Assert.Equal(RequestErrorKind.Validation, failure.Error!.Kind);
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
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
        await using var fixture = CreateProcessorFixture(
            await BootstrapSourceAsync(tenantId, separateAdministrator: true), bus);
        var checkpoints = fixture.Services.GetRequiredService<IProjectionCheckpointStore>();
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken).AsTask());
        Assert.IsType<IOException>(failure.InnerException);
        Assert.Null(failure.Error);
        var interrupted = bus.Grants[^1];
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
        var removal = await inner.SendAsync(new RemoveRolePermission(tenantId, interrupted.RoleId,
            interrupted.Permission, 1), RequestActor.System, TestContext.Current.CancellationToken);
        var standingAdminPermission = interrupted.RoleId == BuiltInRbac.TenantAdministrationRoleId(tenantId) &&
            interrupted.Permission is RbacPermissions.TenantAccess or RbacPermissions.TenantRbacManage;
        Assert.Equal(standingAdminPermission ? RequestErrorKind.Conflict : RequestErrorKind.Forbidden, removal.Error?.Kind);

        // Act
        await fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken);
        Assert.NotEqual(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
        await checkpoints.SaveAsync(BootstrapIdentity, ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        await fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken);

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
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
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
        await using var fixture = CreateProcessorFixture(
            await BootstrapSourceAsync(tenantId, separateAdministrator: true), bus);
        var checkpoints = fixture.Services.GetRequiredService<IProjectionCheckpointStore>();
        var failure = await Assert.ThrowsAsync<ProcessorFailureException>(() =>
            fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken).AsTask());
        Assert.IsType<IOException>(failure.InnerException);
        Assert.Null(failure.Error);
        var interrupted = bus.RoleGrants[^1];
        Assert.Equal(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
        var removed = interrupted.TeamId != BuiltInRbac.AdministratorsTeamId(tenantId);
        if (removed)
            Assert.True((await inner.SendAsync(new RemoveTeamRole(tenantId, interrupted.TeamId, interrupted.RoleId,
                1), RequestActor.System, TestContext.Current.CancellationToken)).IsSuccess);

        // Act
        await fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken);
        Assert.NotEqual(ProjectionCheckpoint.Start,
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
        await checkpoints.SaveAsync(BootstrapIdentity, ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        await fixture.RunProcessorUntilIdleAsync<TenantRbacBootstrapReactor>(ct: TestContext.Current.CancellationToken);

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
            await checkpoints.LoadAsync(BootstrapIdentity, TestContext.Current.CancellationToken));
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

    static EventStreamPattern BootstrapPattern => EventStreamPattern.ForPattern("bdgrz", "tenants");

    static CheckpointIdentity BootstrapIdentity => new("TenantRbacBootstrap", BootstrapPattern);

    /// <summary>Delivers the same fact again from the start, on the bus that recorded the first delivery.</summary>
    static Task ReplayAsync(ReactorScenario first, TenantRegistered registered, CancellationToken cancellationToken) =>
        new ReactorScenario().Given(registered).RunAsync(new TenantRbacBootstrapReactor(TypedReactionBus.For(first)),
            "TenantRbacBootstrap", BootstrapPattern, cancellationToken);

    static Task RunScenarioAsync(ReactorScenario scenario, CancellationToken cancellationToken) =>
        scenario.RunAsync(new TenantRbacBootstrapReactor(TypedReactionBus.For(scenario)), "TenantRbacBootstrap",
            BootstrapPattern, cancellationToken);

    static ApplicationFixture CreateProcessorFixture(InMemoryEventStore events, IRequestBus bus) =>
        new(builder =>
        {
            builder.Services.AddSingleton<IEventStore>(events);
            builder.Services.AddSingleton<IDomainEventReader>(events);
            builder.Services.AddSingleton<IProjectionCheckpointStore, InMemoryProjectionCheckpointStore>();
            builder.AddReactor<TenantRbacBootstrapReactor>("TenantRbacBootstrap",
                BootstrapPattern);
            builder.Services.AddSingleton<IRequestBus>(bus);
        });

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
