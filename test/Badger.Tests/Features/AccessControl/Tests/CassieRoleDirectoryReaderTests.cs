using Badger.Features.AccessControl.Projections;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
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
using Badger.Features.AccessControl.Readers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

/// <summary>
///     Exercises native Cassie ordering, cursor, search, and isolation through the production repository.
/// </summary>
[Trait("Category", "CassieIntegration")]
public sealed class CassieRoleDirectoryReaderTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldReturnStoredRoleGivenMatchingId()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var roleId = Uuid.CreateVersion4();
        await SeedAsync(database.Database, roleId, "Reviewer");
        await using var reader = new CassieRoleDirectoryReader(database.Database);

        // Act
        var role = await reader.GetAsync(TenantId, roleId, CancellationToken.None);

        // Assert
        Assert.NotNull(role);
        Assert.Equal("Reviewer", role.Name);
    }

    [Fact]
    public async Task ShouldReturnNullGivenNoSuchRole()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var reader = new CassieRoleDirectoryReader(database.Database);

        // Act
        var role = await reader.GetAsync(TenantId, Uuid.CreateVersion4(), CancellationToken.None);

        // Assert
        Assert.Null(role);
    }

    [Fact]
    public async Task ShouldReplaceDisplayNameGivenRoleRenameEvent()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var roleId = Uuid.CreateVersion4();
        await SeedAsync(database.Database, roleId, "Tenant Administration");
        await using var reader = new CassieRoleDirectoryReader(database.Database);
        var identity = new CheckpointIdentity("RoleDirectory", EventStreamPattern.ForPattern(TenantId.ToString()));
        await using (var batch = await reader.BeginAsync(
                         new ProjectionBatchContext(identity, ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            await reader.ApplyAsync(RbacFacts.RoleRenamedFact(TenantId, roleId, "Org Admin"), TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var role = await reader.GetAsync(TenantId, roleId, CancellationToken.None);

        // Assert
        Assert.NotNull(role);
        Assert.Equal("Org Admin", role.Name);
    }

    [Fact]
    public async Task ShouldReturnRolesInNameOrderGivenTenantQuery()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Beta");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Alpha");
        await using var reader = new CassieRoleDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(TenantId, null, null, null, descending: false, CancellationToken.None);

        // Assert
        Assert.Equal(["Alpha", "Beta"], page.Items.Select(role => role.Name));
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task ShouldFilterRolesGivenNameSubstring()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Site Reviewer");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Administrator");
        await using var reader = new CassieRoleDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(TenantId, null, null, "review", descending: false, CancellationToken.None);

        // Assert
        var role = Assert.Single(page.Items);
        Assert.Equal("Site Reviewer", role.Name);
    }

    [Fact]
    public async Task ShouldReturnRolesOnlyGivenRequestedTenant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var otherTenantId = Uuid.CreateVersion4();
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Mine", TenantId);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Theirs", otherTenantId);
        await using var reader = new CassieRoleDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(TenantId, null, null, null, descending: false, CancellationToken.None);

        // Assert
        var role = Assert.Single(page.Items);
        Assert.Equal("Mine", role.Name);
    }

    static async Task SeedAsync(CassieProjectionDatabase database, Uuid roleId, string name, Uuid? tenantId = null)
    {
        var tenant = tenantId ?? TenantId;
        await using var repository = new CassieRoleDirectoryReader(database);
        var identity = new CheckpointIdentity("RoleDirectory", EventStreamPattern.ForPattern(tenant.ToString()));
        await using var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        await repository.ApplyAsync(RbacFacts.RoleDefinedFact(tenant, roleId, name));
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
