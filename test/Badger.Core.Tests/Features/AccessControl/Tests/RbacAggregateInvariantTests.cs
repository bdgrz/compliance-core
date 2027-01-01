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
    public void ShouldRejectForeignDefinitionGivenReplay(bool team)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var foreign = Uuid.CreateVersion4();
        var role = new Role(tenant, id);
        var group = new Team(tenant, id);
        var roleFact = RbacFacts.RoleDefinedFact(tenant, id, "Reviewer") with { TenantId = foreign };
        var teamFact = RbacFacts.TeamDefinedFact(tenant, id, "Reviewers") with { TenantId = foreign };

        // Act
        var error = Record.Exception(() =>
        {
            if (team)
                new AggregateScenario<Team>(group).Given(DomainEventSeed.Attach(teamFact, id, 1));
            else
                new AggregateScenario<Role>(role).Given(DomainEventSeed.Attach(roleFact, id, 1));
        });

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRejectRedefinitionGivenDeletedOwnerOnReplay(bool team)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var id = Uuid.CreateVersion4();
        var role = new Role(tenant, id);
        var group = new Team(tenant, id);

        // Act
        var error = Record.Exception(() =>
        {
            if (team)
                new AggregateScenario<Team>(group).Given(DomainEventSeed.Attach(RbacFacts.TeamDefinedFact(tenant, id, "First"), id, 1),
                    DomainEventSeed.Attach(RbacFacts.TeamDeletedFact(tenant, id), id, 2),
                    DomainEventSeed.Attach(RbacFacts.TeamDefinedFact(tenant, id, "Second"), id, 3));
            else
                new AggregateScenario<Role>(role).Given(DomainEventSeed.Attach(RbacFacts.RoleDefinedFact(tenant, id, "First"), id, 1),
                    DomainEventSeed.Attach(RbacFacts.RoleDeletedFact(tenant, id), id, 2),
                    DomainEventSeed.Attach(RbacFacts.RoleDefinedFact(tenant, id, "Second"), id, 3));
        });

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShouldRejectDeletionGivenBuiltInOwnerOnReplay(bool team)
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var id = team ? BuiltInRbac.AdministratorsTeamId(tenant) : BuiltInRbac.ViewerRoleId(tenant);
        var role = new Role(tenant, id);
        var group = new Team(tenant, id);

        // Act
        var error = Record.Exception(() =>
        {
            if (team)
                new AggregateScenario<Team>(group).Given(DomainEventSeed.Attach(RbacFacts.TeamDefinedFact(tenant, id, "Built in"), id, 1),
                    DomainEventSeed.Attach(RbacFacts.TeamDeletedFact(tenant, id), id, 2));
            else
                new AggregateScenario<Role>(role).Given(DomainEventSeed.Attach(RbacFacts.RoleDefinedFact(tenant, id, "Built in"), id, 1),
                    DomainEventSeed.Attach(RbacFacts.RoleDeletedFact(tenant, id), id, 2));
        });

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    [Fact]
    public void ShouldRejectAssignmentGivenEmptyMembershipEpisodeOnReplay()
    {
        // Arrange
        var tenant = Uuid.CreateVersion4();
        var team = Uuid.CreateVersion4();
        var member = Uuid.CreateVersion4();
        var owner = new TeamMember(tenant, team, member);
        var fact = TeamMemberFacts.Assigned(tenant, team, member) with { MembershipEpisodeId = Uuid.Empty };

        // Act
        var error = Record.Exception(() => new AggregateScenario<TeamMember>(owner).Given(DomainEventSeed.Attach(fact, owner.Id, 1)));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }
}
