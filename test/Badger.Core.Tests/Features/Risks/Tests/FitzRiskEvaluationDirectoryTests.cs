using Badger.Tests.Testing;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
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
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Readers;
using Badger.Features.Risks.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class FitzRiskEvaluationDirectoryTests
{
    static readonly DateTimeOffset Now = new(2026, 9, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task ShouldProjectCurrentStateAndOrderedHistoryGivenEvaluationEvents()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        var programId = Uuid.CreateVersion4();
        var riskId = Uuid.CreateVersion4();
        await using var native = new RiskEvaluationSourceFixture();
        var directory = new FitzRiskEvaluationDirectory(native.Kv, native.Evaluations);
        var events = await EventsAsync(native, tenantId, programId, riskId);
        await using (var batch = await directory.BeginAsync(new ProjectionBatchContext(
                         Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken))
        {
            foreach (var domainEvent in events)
                await directory.ApplyAsync(domainEvent, TestContext.Current.CancellationToken);
            await batch.CommitAsync(ProjectionCheckpoint.Start, TestContext.Current.CancellationToken);
        }

        // Act
        var current = await directory.GetAsync(tenantId, riskId, TestContext.Current.CancellationToken);
        var history = await directory.ListHistoryAsync(tenantId, riskId, 2, null, TestContext.Current.CancellationToken);
        var rest = await directory.ListHistoryAsync(tenantId, riskId, 2, history.NextCursor, TestContext.Current.CancellationToken);
        var alien = await directory.GetAsync(Uuid.CreateVersion4(), riskId, TestContext.Current.CancellationToken);

        // Assert
        Assert.NotNull(current);
        Assert.Equal(3, current.Revision);
        Assert.Equal("accept", current.Treatment!.Kind);
        Assert.Equal(2, current.Assessments.Count);
        Assert.Equal([1L, 2L], history.Items.Select(item => item.Revision));
        Assert.Equal("assessment_recorded", history.Items[0].Kind);
        Assert.Equal("treatment_chosen", history.Items[1].Kind);
        Assert.Equal("assessment_recorded", Assert.Single(rest.Items).Kind);
        Assert.Null(alien);
    }

    [Fact]
    public async Task ShouldRejectOutOfOrderRevisionGivenMissingPredecessor()
    {
        // Arrange
        var tenantId = Uuid.CreateVersion4();
        await using var native = new RiskEvaluationSourceFixture();
        var directory = new FitzRiskEvaluationDirectory(native.Kv, native.Evaluations);
        var events = await EventsAsync(native, tenantId, Uuid.CreateVersion4(), Uuid.CreateVersion4());
        await using var batch = await directory.BeginAsync(new ProjectionBatchContext(
            Identity(tenantId), ProjectionCheckpoint.Start), TestContext.Current.CancellationToken);

        // Act
        var failure = await Record.ExceptionAsync(async () =>
            await directory.ApplyAsync(events[1], TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(failure);
    }

    static async Task<IReadOnlyList<DomainEvent>> EventsAsync(RiskEvaluationSourceFixture native, Uuid tenantId, Uuid programId, Uuid riskId)
    {
        var method = new RiskMethodRules(tenantId, programId);
        Assert.Null(method.Publish(programId, 0, RiskMethodTests.Scale(), RiskMethodTests.Scale(),
            12, ActorReference.ForMember(Uuid.CreateVersion4(), "Lead"), Now));
        var evaluation = new RiskEvaluationRules(tenantId, riskId);
        var assessor = Uuid.CreateVersion4();
        Assert.Null(evaluation.RecordAssessment(programId, 0, Uuid.CreateVersion4(),
            method.Current!, "inherent", 4, 4, "High", assessor, "Assessor", Now));
        Assert.Null(evaluation.ChooseTreatment(programId, 1, "accept", "Accept it", assessor,
            "Assessor", Now));
        Assert.Null(evaluation.RecordAssessment(programId, 2, Uuid.CreateVersion4(),
            method.Current!, "residual", 2, 2, "Low", assessor, "Assessor", Now));
        await native.SeedAsync(evaluation);
        return await native.FactsAsync(tenantId, riskId);
    }

    static CheckpointIdentity Identity(Uuid tenantId) => new("RiskEvaluationDirectoryV2",
        EventStreamPattern.ForPattern(tenantId.ToString(), "risk-evaluations"));
}
