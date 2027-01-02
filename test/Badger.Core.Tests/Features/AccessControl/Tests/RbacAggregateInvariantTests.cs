using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Features.AccessControl.Tests;

public sealed class RbacAggregateInvariantTests
{
    [Fact]
    public void ShouldRejectRenameGivenUndefinedCustomRole()
    {
        // Arrange
        var role = new Role(Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var scenario = new AggregateScenario<Role>(role);

        // Act
        var result = role.Rename("Reviewer");

        // Assert
        Assert.Equal(RequestErrorKind.NotFound, result.Error?.Kind);
        Assert.Empty(scenario.PendingEvents);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRejectDefinitionGivenDifferentCreationIdentity(bool team)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var command = Uuid.CreateVersion4();
        var role = new Role(tenant, id);
        var group = new Team(tenant, id);

        // Act
        var result = team
            ? group.Define(RbacFacts.Provenance(group, "DefineTeam", command), TenantFacts.Response(), "Reviewers")
            : role.Define(RbacFacts.Provenance(role, "DefineRole", command), TenantFacts.Response(), "Reviewer");

        // Assert
        Assert.False(result.IsSuccess);
        Assert.False(team ? group.IsActive : role.IsActive);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRefuseRedefinitionWithoutFactGivenDeletedOwner(bool team)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var role = new Role(tenant, id);
        var group = new Team(tenant, id);
        var roles = new AggregateScenario<Role>(role).Given(
            DomainEventSeed.Attach(RbacFacts.RoleDefinedFact(tenant, id, "First"), id, 1),
            DomainEventSeed.Attach(RbacFacts.RoleDeletedFact(tenant, id), id, 2));
        var teams = new AggregateScenario<Team>(group).Given(
            DomainEventSeed.Attach(RbacFacts.TeamDefinedFact(tenant, id, "First"), id, 1),
            DomainEventSeed.Attach(RbacFacts.TeamDeletedFact(tenant, id), id, 2));

        // Act
        var result = team
            ? group.Define(RbacFacts.Provenance(group, "DefineTeam", id), TenantFacts.Response(), "Second")
            : role.Define(RbacFacts.Provenance(role, "DefineRole", id), TenantFacts.Response(), "Second");

        // Assert
        Assert.Equal(RequestErrorKind.Conflict, result.Error?.Kind);
        Assert.Empty(roles.PendingEvents);
        Assert.Empty(teams.PendingEvents);
    }

    [Fact]
    public void ShouldRefuseAssignmentWithoutFactGivenEmptyMembershipEpisode()
    {
        // Arrange
        var owner = new TeamMember(Uuid.CreateVersion4(), Uuid.CreateVersion4(), Uuid.CreateVersion4());
        var scenario = new AggregateScenario<TeamMember>(owner);

        // Act
        var result = owner.Assign(RbacFacts.Provenance(owner, "AssignTeamMember", Uuid.CreateVersion4()),
            TenantFacts.Response(), Uuid.Empty, 0, 0);

        // Assert
        Assert.Equal(RequestErrorKind.Validation, result.Error?.Kind);
        Assert.Empty(scenario.PendingEvents);
    }
}
