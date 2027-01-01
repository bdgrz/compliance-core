using Badger.Features.Boundaries.Projections;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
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
using Badger.Features.Boundaries.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Boundaries.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class BoundaryOwnerScopedIdentityTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ShouldKeepBothOwnersDiscoverableGivenReusedLocalDecisionOrSuccessorIdentity(bool sharedVersion)
    {
        // Arrange
        await using var native = new BoundaryProjectionScenario();
        var tenant = Uuid.CreateVersion4();
        var program = Uuid.CreateVersion4();
        var boundaries = new[] { Uuid.CreateVersion4(), Uuid.CreateVersion4() };
        var command = Uuid.CreateVersion4();
        var shared = sharedVersion ? Uuid.CreateVersion5(command, "draft") : command;
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var approver = Uuid.CreateVersion4();
        var now = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        foreach (var boundary in boundaries)
        {
            var draft = Uuid.CreateVersion5(boundary, "draft-1");
            var rules = new BoundaryRules(tenant, boundary);
            Assert.True(rules.Create(program, draft, new BoundaryContent("Scope", "readiness", ["security"], []),
                author, "Author", now).IsSuccess);
            var review = sharedVersion ? Uuid.CreateVersion4() : shared;
            Assert.Null(rules.Review(draft, 1, review, "accept", "Independent review", reviewer, "Reviewer", now.AddMinutes(1)));
            if (sharedVersion)
            {
                Assert.Null(rules.Approve(draft, 1, Uuid.CreateVersion4(), review, new DateOnly(2027, 1, 1),
                    "Approved", "digest", approver, "Approver", now.AddMinutes(2)));
                Assert.Null(rules.ProposeSuccessor(draft, shared, new BoundaryContent("Successor scope", "readiness", ["security"], []),
                    author, "Author", now.AddMinutes(3), command));
                review = Uuid.CreateVersion4();
                Assert.Null(rules.Review(shared, 1, review, "accept", "Independent successor review", reviewer, "Reviewer", now.AddMinutes(4)));
                Assert.Null(rules.Approve(shared, 1, Uuid.CreateVersion4(), review, new DateOnly(2027, 2, 1),
                    "Approved", "digest", approver, "Approver", now.AddMinutes(5)));
            }
            await native.PublishAsync(rules);
        }
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieBoundarySchema.Statements, TestContext.Current.CancellationToken);
        await using var directory = new CassieBoundaryDirectory(database.Database, native.Boundaries);

        // Act
        await native.ProjectAsync(directory, directory.ApplyAsync, CassieBoundaryDirectory.ProjectorName, tenant);

        // Assert
        foreach (var boundary in boundaries)
        {
            if (sharedVersion)
                Assert.Equal(boundary, (await directory.GetVersionAsync(tenant, boundary, shared, TestContext.Current.CancellationToken))?.BoundaryId);
            else
                Assert.Equal(boundary, (await directory.GetDecisionAsync(tenant, boundary, shared, TestContext.Current.CancellationToken))?.BoundaryId);
        }
    }
}
