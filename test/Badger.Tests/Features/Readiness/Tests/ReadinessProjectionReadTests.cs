using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Changes.Tests;
using Badger.Tests.Features.Commitments.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Controls.Tests;
using Badger.Tests.Features.Criteria.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Queries;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Readiness.Tests;

public sealed class ReadinessProjectionReadTests
{
    [Fact]
    public async Task ShouldExposeAssessmentOnlyAfterAdoptionGivenAdmittedRun()
    {
        // Arrange
        var fixture = await ReadinessAssessmentHandlerTests.Fixture.CreateAsync();
        await using var provider = fixture.Provider;
        var assessmentId = Uuid.CreateVersion4();
        await fixture.Scenario(fixture.RunnerUserId)
            .When(new RunReadinessAssessment(assessmentId, fixture.TenantId, fixture.ProgramId, 0), TestContext.Current.CancellationToken).ExpectSuccess();
        var before = await fixture.QueryAsync<ListReadinessAssessments, Page<ReadinessAssessmentSummaryView>>(
            new ListReadinessAssessments(fixture.TenantId, fixture.ProgramId));

        // Act
        var process = await ReadinessProcesses.RunRunAsync(provider, fixture.TenantId, fixture.ProgramId, assessmentId,
            TestContext.Current.CancellationToken);
        var after = await fixture.QueryAsync<ListReadinessAssessments, Page<ReadinessAssessmentSummaryView>>(
            new ListReadinessAssessments(fixture.TenantId, fixture.ProgramId));

        // Assert
        Assert.Empty(before.Items);
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.Equal(assessmentId, Assert.Single(after.Items).AssessmentId);
    }
}
