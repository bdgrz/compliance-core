using Badger.Features.AccessControl.Projections;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.AccessControl.Tests;

/// <summary>
///     Exercises native Cassie ordering, cursor, search, and tenant isolation through the production repository.
/// </summary>
[Trait("Category", "CassieIntegration")]
public sealed class CassieTeamDirectoryReaderTests
{
    static readonly Uuid TenantId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldReturnStoredTeamGivenMatchingId()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var teamId = Uuid.CreateVersion4();
        await SeedAsync(database.Database, teamId, "Reviewers");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var team = await reader.GetAsync(TenantId, teamId, CancellationToken.None);

        // Assert
        Assert.NotNull(team);
        Assert.Equal("Reviewers", team.Name);
    }

    [Fact]
    public async Task ShouldReturnNullGivenNoSuchTeam()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var team = await reader.GetAsync(TenantId, Uuid.CreateVersion4(), CancellationToken.None);

        // Assert
        Assert.Null(team);
    }

    [Fact]
    public async Task ShouldReturnTeamsInNameOrderGivenTenantQuery()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Beta");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Alpha");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(
            TenantId, null, null, null, descending: false, CancellationToken.None);

        // Assert
        Assert.Equal(["Alpha", "Beta"], page.Items.Select(team => team.Name));
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task ShouldPaginateResultsGivenReturnedCursor()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var first = Uuid.CreateVersion4();
        var second = Uuid.CreateVersion4();
        await SeedAsync(database.Database, first, "Alpha");
        await SeedAsync(database.Database, second, "Beta");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var firstPage = await reader.ListAsync(TenantId, 1, null, null, descending: false, CancellationToken.None);

        // Assert
        Assert.Single(firstPage.Items);
        Assert.NotNull(firstPage.NextCursor);

        var secondPage = await reader.ListAsync(
            TenantId, 1, firstPage.NextCursor, null, descending: false, CancellationToken.None);

        Assert.Single(secondPage.Items);
        Assert.NotEqual(firstPage.Items[0].TeamId, secondPage.Items[0].TeamId);
        Assert.Null(secondPage.NextCursor);
    }

    [Fact]
    public async Task ShouldFilterTeamsGivenNamePrefix()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Reviewers");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Administrators");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(
            TenantId, null, null, "review", descending: false, CancellationToken.None);

        // Assert
        var team = Assert.Single(page.Items);
        Assert.Equal("Reviewers", team.Name);
    }

    // Regression test: Search must match a substring anywhere in the name, not just a prefix — the
    // KvDirectory 1.3.0 migration briefly narrowed this to prefix-only before being caught and fixed.
    [Fact]
    public async Task ShouldFilterTeamsGivenNameSubstring()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Site Reviewers");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Administrators");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(
            TenantId, null, null, "review", descending: false, CancellationToken.None);

        // Assert
        var team = Assert.Single(page.Items);
        Assert.Equal("Site Reviewers", team.Name);
    }

    [Fact]
    public async Task ShouldPaginateSearchResultsGivenReturnedCursor()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Alpha Reviewers");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Beta");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Gamma Reviewers");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var firstPage = await reader.ListAsync(
            TenantId, 1, null, "review", descending: false, CancellationToken.None);

        // Assert
        Assert.Equal(["Alpha Reviewers"], firstPage.Items.Select(team => team.Name));
        Assert.NotNull(firstPage.NextCursor);

        var secondPage = await reader.ListAsync(
            TenantId, 1, firstPage.NextCursor, "review", descending: false, CancellationToken.None);
        Assert.Equal(["Gamma Reviewers"], secondPage.Items.Select(team => team.Name));
        Assert.Null(secondPage.NextCursor);
    }

    [Fact]
    public async Task ShouldSortTeamsDescendingGivenNameOrder()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Alpha");
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Beta");
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(TenantId, null, null, null, descending: true, CancellationToken.None);

        // Assert
        Assert.Equal(["Beta", "Alpha"], page.Items.Select(team => team.Name));
    }

    [Fact]
    public async Task ShouldReturnTeamsOnlyGivenRequestedTenant()
    {
        // Arrange
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieAccessControlSchema.Statements, ct: TestContext.Current.CancellationToken);
        var otherTenantId = Uuid.CreateVersion4();
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Mine", TenantId);
        await SeedAsync(database.Database, Uuid.CreateVersion4(), "Theirs", otherTenantId);
        await using var reader = new CassieTeamDirectoryReader(database.Database);

        // Act
        var page = await reader.ListAsync(
            TenantId, null, null, null, descending: false, CancellationToken.None);

        // Assert
        var team = Assert.Single(page.Items);
        Assert.Equal("Mine", team.Name);
    }

    static async Task SeedAsync(CassieProjectionDatabase database, Uuid teamId, string name, Uuid? tenantId = null)
    {
        var tenant = tenantId ?? TenantId;
        await using var repository = new CassieTeamDirectoryReader(database);
        var identity = new CheckpointIdentity("TeamDirectory", EventStreamPattern.ForPattern(tenant.ToString()));
        await using var batch = await repository.BeginAsync(new ProjectionBatchContext(identity, ProjectionCheckpoint.Start));
        await repository.ApplyAsync(RbacFacts.TeamDefinedFact(tenant, teamId, name));
        await batch.CommitAsync(ProjectionCheckpoint.Start);
    }
}
