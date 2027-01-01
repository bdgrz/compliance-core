using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class RoleRenameTests
{
    [Fact]
    public void ShouldRecordRenameGivenAnExistingRole()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var roleId = Uuid.CreateVersion4();
        var role = new Role(tenantId, roleId);
        _ = role.Define("Old role name");
        var scenario = new AggregateScenario<Role>(role);

        // Act
        var result = role.Rename("New role name");

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Contains(scenario.PendingEvents, ev => ev is RoleRenamed
        {
            RoleId: var renamedId, Name: "New role name",
        } && renamedId == roleId);
    }

    [Fact]
    public void ShouldRefuseBuiltinCreationGivenRenameOnUninitializedTenant()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.TenantAdministrationRoleId(tenantId);
        var role = new Role(tenantId, roleId);
        var scenario = new AggregateScenario<Role>(role);

        // Act
        var result = role.Rename(BuiltInRbac.TenantAdministrationRoleName);

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(scenario.PendingEvents);
    }

    [Fact]
    public void ShouldRejectBuiltInRenameHistoryGivenImmutableRoleIdentity()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var roleId = BuiltInRbac.ComplianceManagementRoleId(tenantId);
        var history = new AggregateScenario<Role>(new Role(tenantId, roleId))
            .Given(DomainEventSeed.Attach(RbacFacts.RoleDefinedFact(tenantId, roleId, "Compliance Manager"), roleId, 1));
        var renamed = DomainEventSeed.Attach(RbacFacts.RoleRenamedFact(tenantId, roleId,
            BuiltInRbac.ComplianceManagementRoleName), roleId, 2);

        // Act
        // Assert
        Assert.Throws<InvalidOperationException>(() => history.Given(renamed));
        Assert.Empty(history.PendingEvents);
    }
}
