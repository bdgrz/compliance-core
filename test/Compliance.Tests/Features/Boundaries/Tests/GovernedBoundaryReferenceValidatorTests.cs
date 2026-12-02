using Cntryl.Portia;
using Bdgrz.Compliance.Features.Applications.Contracts;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.Boundaries.Rules;
using Bdgrz.Compliance.Features.NativeOperations.Models;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Snapshots.Projections;
using Bdgrz.Compliance.Features.TechnologyInventory.Contracts;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.Controls.Tests;
using Bdgrz.Compliance.Tests.Features.Remediation.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Features.Boundaries.Models;
using Bdgrz.Compliance.Features.Providers.Projections;
namespace Bdgrz.Compliance.Tests.Features.Boundaries.Tests;

public sealed class GovernedBoundaryReferenceValidatorTests
{
    [Fact]
    public async Task ShouldAcceptOnlyActiveSameProgramServiceGivenGovernedBoundaryReference()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var serviceId = Uuid.CreateVersion4();
        var activity = new ServiceActivity(tenantId, programId, serviceId);
        var validator = new GovernedBoundaryReferenceValidator(activity,
            new ApplicationActivity(tenantId, Uuid.CreateVersion4(), Uuid.CreateVersion4()));

        // Act
        var content = Content("service", serviceId);


        // Assert
        Assert.True((await validator.ValidateAsync(tenantId, programId, content, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.False((await validator.ValidateAsync(Uuid.CreateVersion4(), programId, content, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.False((await validator.ValidateAsync(tenantId, Uuid.CreateVersion4(), content, TestContext.Current.CancellationToken)).IsSuccess);
        activity.Active = false;
        Assert.False((await validator.ValidateAsync(tenantId, programId, content, TestContext.Current.CancellationToken)).IsSuccess);
        Assert.False((await validator.ValidateAsync(tenantId, programId,
            Content("provider", serviceId), TestContext.Current.CancellationToken)).IsSuccess);
    }

    [Fact]
    public async Task ShouldAcceptSameTenantApplicationAndInstanceGivenGovernedBoundaryReferences()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var applicationId = Uuid.CreateVersion4();
        var instanceId = Uuid.CreateVersion4();
        var applications = new ApplicationActivity(tenantId, applicationId, instanceId);
        var validator = new GovernedBoundaryReferenceValidator(
            new ServiceActivity(tenantId, programId, Uuid.CreateVersion4()), applications);

        // Act
        var application = await validator.ValidateAsync(tenantId, programId,
            Content("application", applicationId), TestContext.Current.CancellationToken);
        var instance = await validator.ValidateAsync(tenantId, programId,
            Content("system_instance", instanceId), TestContext.Current.CancellationToken);
        var foreignApplication = await validator.ValidateAsync(Uuid.CreateVersion4(), programId,
            Content("application", applicationId), TestContext.Current.CancellationToken);
        var foreignInstance = await validator.ValidateAsync(Uuid.CreateVersion4(), programId,
            Content("system_instance", instanceId), TestContext.Current.CancellationToken);
        var wrongApplicationId = await validator.ValidateAsync(tenantId, programId,
            Content("application", instanceId), TestContext.Current.CancellationToken);
        var wrongInstanceId = await validator.ValidateAsync(tenantId, programId,
            Content("system_instance", applicationId), TestContext.Current.CancellationToken);
        applications.InstanceProjected = false;
        var lag = await validator.ValidateAsync(tenantId, programId,
            Content("system_instance", instanceId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(application.IsSuccess);
        Assert.True(instance.IsSuccess);
        Assert.False(foreignApplication.IsSuccess);
        Assert.False(foreignInstance.IsSuccess);
        Assert.False(wrongApplicationId.IsSuccess);
        Assert.False(wrongInstanceId.IsSuccess);
        Assert.False(lag.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, lag.Error.Kind);
        Assert.True(lag.Error.IsTransient);
        Assert.False(foreignInstance.Error.IsTransient);
    }

    [Fact]
    public async Task ShouldResolveActiveInventoryRecordsGivenTechnologyScopeReferences()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var assetId = Uuid.CreateVersion4();
        var validator = new GovernedBoundaryReferenceValidator(
            new ServiceActivity(tenantId, programId, Uuid.CreateVersion4()),
            new ApplicationActivity(tenantId, Uuid.CreateVersion4(), Uuid.CreateVersion4()),
            new InventoryActivity(tenantId, "information", assetId));

        // Act
        var active = await validator.ValidateAsync(tenantId, programId,
            Content("information", assetId), TestContext.Current.CancellationToken);
        var foreign = await validator.ValidateAsync(Uuid.CreateVersion4(), programId,
            Content("information", assetId), TestContext.Current.CancellationToken);
        var wrongType = await validator.ValidateAsync(tenantId, programId,
            Content("data_flow", assetId), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(active.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, foreign.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, wrongType.Error!.Kind);
    }

    [Theory]
    [InlineData("location")]
    [InlineData("process")]
    public async Task ShouldResolveGovernedRegisterRecordsGivenLocationOrProcessScopeReferences(
        string subjectType)
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var recordId = Uuid.CreateVersion4();
        var validator = new GovernedBoundaryReferenceValidator(
            new ServiceActivity(tenantId, programId, Uuid.CreateVersion4()),
            new ApplicationActivity(tenantId, Uuid.CreateVersion4(), Uuid.CreateVersion4()),
            new InventoryActivity(tenantId, subjectType, recordId));

        // Act
        var active = await validator.ValidateAsync(tenantId, programId, Content(subjectType, recordId), TestContext.Current.CancellationToken);
        var foreign = await validator.ValidateAsync(Uuid.CreateVersion4(), programId,
            Content(subjectType, recordId), TestContext.Current.CancellationToken);
        var unknown = await validator.ValidateAsync(tenantId, programId,
            Content(subjectType, Uuid.CreateVersion4()), TestContext.Current.CancellationToken);

        // Assert
        Assert.True(active.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, foreign.Error!.Kind);
        Assert.Equal(RequestErrorKind.Conflict, unknown.Error!.Kind);
    }

    sealed class InventoryActivity(Uuid tenantId, string subjectType, Uuid recordId)
        : ITechnologyInventoryActivity
    {
        public ValueTask<bool> IsActiveAsync(Uuid tenant, string subject, Uuid id,
            CancellationToken ct = default) =>
            ValueTask.FromResult(tenant == tenantId && subject == subjectType && id == recordId);
    }

    static BoundaryContent Content(string subjectType, Uuid serviceId) =>
        new("Scope", "readiness", ["security"],
        [new BoundaryScopeEntry(Uuid.CreateVersion4(), "inclusion", subjectType,
            "Payroll", serviceId, "Operations", "In scope", false)]);

    sealed class ServiceActivity(Uuid tenantId, Uuid programId, Uuid serviceId) : IClientServiceActivity
    {
        public bool Active { get; set; } = true;

        public ValueTask<bool> IsActiveAsync(Uuid requestedTenantId, Uuid requestedProgramId,
            Uuid requestedServiceId,
            CancellationToken ct = default) => ValueTask.FromResult(
            Active && requestedTenantId == tenantId && requestedProgramId == programId &&
            requestedServiceId == serviceId);
    }

    sealed class ApplicationActivity(Uuid tenantId, Uuid applicationId, Uuid instanceId)
        : IApplicationInventoryActivity
    {
        public bool InstanceProjected { get; set; } = true;

        public ValueTask<bool> IsDeclaredAsync(Uuid requestedTenantId,
            Uuid requestedApplicationId, CancellationToken ct = default) =>
            ValueTask.FromResult(requestedTenantId == tenantId &&
                requestedApplicationId == applicationId);

        public ValueTask<SystemInstanceReferenceState> GetInstanceStateAsync(
            Uuid requestedTenantId, Uuid requestedInstanceId, CancellationToken ct = default) =>
            ValueTask.FromResult(requestedTenantId != tenantId || requestedInstanceId != instanceId
                ? SystemInstanceReferenceState.Missing
                : InstanceProjected
                    ? SystemInstanceReferenceState.Declared
                    : SystemInstanceReferenceState.Pending);
    }
}
