using Bdgrz.Compliance.Features.AccessControl.Projections;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Models;
using Bdgrz.Compliance.Features.Applications.Models;
using Bdgrz.Compliance.Features.AuditPackages.Models;
using Bdgrz.Compliance.Features.AuditPopulations.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Models;
using Bdgrz.Compliance.Features.AuditorRequests.Processes;
using Bdgrz.Compliance.Features.ControlMappings.History;
using Bdgrz.Compliance.Features.Controls.Contracts;
using Bdgrz.Compliance.Features.Evaluations.Rules;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.Evidence.Rules;
using Bdgrz.Compliance.Features.Incidents.Rules;
using Bdgrz.Compliance.Features.NamedRecords.Contracts;
using Bdgrz.Compliance.Features.NamedRecords.Processes;
using Bdgrz.Compliance.Features.NativeOperations.History;
using Bdgrz.Compliance.Features.Operations.History;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Operations.Rules;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Features.Providers.History;
using Bdgrz.Compliance.Features.Providers.Rules;
using Bdgrz.Compliance.Features.Readiness.Rules;
using Bdgrz.Compliance.Features.Remediation.Processes;
using Bdgrz.Compliance.Features.Retention.Models;
using Bdgrz.Compliance.Features.SourceFacts.Models;
using Bdgrz.Compliance.Features.SourceFacts.Rules;
using Bdgrz.Compliance.Features.SystemDescription.Projections;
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
using Bdgrz.Compliance.Features.AccessControl.Aggregates;
using Bdgrz.Compliance.Features.AccessControl.Readers;
using Bdgrz.Compliance.Features.AttestRecords.Commands;
using Bdgrz.Compliance.Features.Exports.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests.Features.AccessControl.Tests;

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
