using System.Collections;
using System.Reflection;
using Badger.Tests.Testing;
using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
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
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Exports.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.MethodologyTemplates.Tests;
using Badger.Tests.Features.NamedRecords.Tests;
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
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
using Badger.Features.Controls.Aggregates;
using Badger.Features.Controls.Models;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Evaluations.Commands;
using Badger.Features.Evaluations.Events;
using Badger.Features.Evaluations.Models;
using Badger.Features.Evaluations.Queries;
using Badger.Features.Evaluations.Readers;
using Badger.Features.Policies.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Evaluations.Tests;

public sealed class ControlEvaluationPlanHandlerTests
{
    static readonly IReadOnlyList<EvaluationProcedureStep> Steps =
    [
        new("design", "inspection",
            [new EvaluationInspectedItem("record", "policy/access-review", "v3")],
            "Policy requires a monthly signed review."),
        new("implementation", "reperformance",
            [new EvaluationInspectedItem("artifact", "exports/q3.csv", "sha256:ab12")],
            "Every leaver was removed."),
    ];

    [Theory]
    [InlineData("control_version")]
    [InlineData("logical_id")]
    [InlineData("content_digest")]
    public async Task ShouldRejectContradictoryPlanBodyGivenNativeVersionSource(string fault)
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        await fixture.DefineEvaluationPlanAsync(0, "Original objective", Steps);
        var owner = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlEvaluationPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId));
        var fact = Assert.IsType<ControlEvaluationPlanVersionDefined>(owner.Latest);
        var changed = fault switch
        {
            "control_version" => fact with { ControlVersionId = Uuid.CreateVersion4() },
            "logical_id" => fact with { PlanVersionId = Uuid.CreateVersion4() },
            "content_digest" => fact with { Content = fact.Content with { Sha256 = new string('f', 64) } },
            _ => fact,
        };

        // Act
        var error = await Record.ExceptionAsync(async () =>
            await ControlEvaluationPlanReader.ReadVersionAsync(fixture.Content, changed, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<ImmutableContentIntegrityException>(error);
    }

    [Fact]
    public async Task ShouldKeepEvaluationPlanAuthorityBoundedGivenManyDefinitionsWithHistoricalReads()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        ControlEvaluationPlanVersionView? first = null;
        for (var version = 0; version < 32; version++)
        {
            var defined = await fixture.DefineEvaluationPlanAsync(version, $"Evaluation objective {version + 1}", Steps);
            first ??= defined;
        }

        // Act
        var owner = await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlEvaluationPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId));
        var historical = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluationPlanVersion(
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, first!.PlanVersionId));

        // Assert
        Assert.Equal(32, owner.Revision);
        Assert.Equal("Evaluation objective 1", historical.Objective);
        Assert.All(typeof(ControlEvaluationPlan).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly), field =>
            Assert.False(field.GetValue(owner) is ICollection { Count: > 2 },
                $"The evaluation plan owner retains lifetime definitions in {field.Name}."));
    }

    [Fact]
    public async Task ShouldReplayOriginalPlanVersionGivenFreshTransportRequestAfterSuccessor()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var request = new DefineControlEvaluationPlan(fixture.TenantId, fixture.ProgramId, fixture.ControlId,
            fixture.ControlVersionId, 0, "Original evaluation objective", Steps, false);
        var first = (await fixture.AsAsync(fixture.LeadUserId, request)).Value;
        await fixture.DefineEvaluationPlanAsync(1, "Successor objective", Steps);

        // Act
        var replay = (await fixture.AsAsync(fixture.LeadUserId, request)).Value;

        // Assert
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(first, ComplianceCoreJsonContext.Default.ControlEvaluationPlanVersionView),
            System.Text.Json.JsonSerializer.Serialize(replay, ComplianceCoreJsonContext.Default.ControlEvaluationPlanVersionView));
        Assert.Equal(1, replay.Version);
    }

    [Fact]
    public async Task ShouldReadStablePlanHistoryGivenManagerDefinesSuccessor()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var first = await fixture.DefineEvaluationPlanAsync(0,
            "Management reviews access.", Steps, testerIndependenceRequired: true);

        // Act
        var second = await fixture.DefineEvaluationPlanAsync(first.Version,
            "Management reviews privileged access monthly.", Steps);
        var read = await fixture.AsAsync(fixture.OutsiderUserId,
            new GetControlEvaluationPlanVersion(fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, first.PlanVersionId));
        var history = await fixture.AsAsync(fixture.OutsiderUserId,
            new ListControlEvaluationPlanVersions(fixture.TenantId, fixture.ProgramId,
                fixture.ControlId));

        // Assert
        Assert.Equal(1, first.Version);
        Assert.Equal(2, second.Version);
        Assert.Equal(fixture.ControlVersionId, first.ControlVersionId);
        Assert.Equal(first.Objective, read.Objective);
        Assert.True(read.TesterIndependenceRequired);
        Assert.Equal([1L, 2L], history.Items.Select(static item => item.Version));
        Assert.Equal(first.PlanVersionId, history.Items[0].PlanVersionId);
    }

    [Fact]
    public async Task ShouldRejectUnsupportedPageLimitGivenPlanHistoryList()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        // Act
        // Assert
        await fixture.Scenario(fixture.OutsiderUserId)
            .When(new ListControlEvaluationPlanVersions(fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, 0), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
        await fixture.Scenario(fixture.OutsiderUserId)
            .When(new ListControlEvaluationPlanVersions(fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, 201), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);
    }

    [Fact]
    public async Task ShouldRequireProgramManagerGivenPlanDefinition()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        // Act
        // Assert
        await fixture.Scenario(fixture.OwnerUserId)
            .When(new DefineControlEvaluationPlan(fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, fixture.ControlVersionId, 0, "Evaluate the control.",
                Steps, false), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
    }

    [Fact]
    public async Task ShouldRequireApprovedControlVersionGivenPlanDefinition()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();

        // Act
        // Assert
        await fixture.Scenario(fixture.LeadUserId)
            .When(new DefineControlEvaluationPlan(fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, Uuid.CreateVersion4(), 0, "Evaluate the control.", Steps, false), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
    }

    [Fact]
    public async Task ShouldFreezeExactPlanAndRejectOldVersionGivenPlanChangesAfterStart()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var first = await fixture.DefineEvaluationPlanAsync(0, "Evaluate access review.", Steps);

        // Act
        var started = await fixture.AsAsync(fixture.OwnerUserId, new StartControlEvaluation(Uuid.CreateVersion4(),
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, first.PlanVersionId));
        var second = await fixture.DefineEvaluationPlanAsync(first.Version,
            "Evaluate privileged access review.", Steps);
        var read = await fixture.AsAsync(fixture.OutsiderUserId, new GetControlEvaluation(
            fixture.TenantId, fixture.ProgramId, fixture.ControlId, started.EvaluationId));

        // Assert
        Assert.Equal(first.PlanVersionId, read.PlanVersionId);
        Assert.Equal(first.Version, read.PlanVersion);
        Assert.Equal(first.Steps.Count, read.Steps.Count);
        for (var index = 0; index < first.Steps.Count; index++)
        {
            Assert.Equal(first.Steps[index].Assertion, read.Steps[index].Assertion);
            Assert.Equal(first.Steps[index].Method, read.Steps[index].Method);
            Assert.Equal(first.Steps[index].ExpectedCondition,
                read.Steps[index].ExpectedCondition);
            Assert.Equal(first.Steps[index].InspectedItems.Select(static item =>
                    (item.Kind, item.Reference, item.Version)),
                read.Steps[index].InspectedItems.Select(static item =>
                    (item.Kind, item.Reference, item.Version)));
        }
        Assert.Equal(2, second.Version);
        await fixture.Scenario(fixture.OwnerUserId)
            .When(new StartControlEvaluation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, first.PlanVersionId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
    }

    [Fact]
    public async Task ShouldRequireIndependentEvaluatorGivenPlanFlag()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.DefineEvaluationPlanAsync(0, "Independent test.", Steps,
            testerIndependenceRequired: true);

        // Act
        await fixture.Scenario(fixture.OwnerUserId)
            .When(new StartControlEvaluation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, plan.PlanVersionId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);
        var startedByManager = await fixture.AsAsync(fixture.LeadUserId,
            new StartControlEvaluation(Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId,
                fixture.ControlId, plan.PlanVersionId));

        // Assert
        Assert.Equal(fixture.LeadMemberId, startedByManager.EvaluatorMemberId);
    }

    [Fact]
    public async Task ShouldRefuseEvaluatorGivenSecondMemberLinkedToControlOwnerPerson()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var controlId = ControlDraft.IdFor(fixture.TenantId, fixture.ProgramId, "AC-PERSON");
        var reviewId = Uuid.CreateVersion4();
        var admin = Uuid.CreateVersion4();
        var now = DateTimeOffset.UtcNow;
        await ProgramManagementServices.SeedAsync(fixture.Provider, new ControlRules(fixture.TenantId, controlId), control =>
        {
            Assert.True(control.Create(fixture.ProgramId, Uuid.CreateVersion4(), "AC-PERSON",
                new ControlDraftContent("Access review", "Review access", "Management reviews user access",
                    "Monthly review.", ["Signed review record"]), admin, "Admin", now).IsSuccess);
            Assert.Null(control.DesignatePersonOwner(fixture.ProgramId, 1, Uuid.CreateVersion4(), fixture.PersonId, [],
                "Accountable owner.", admin, ActorReference.ForMember(admin, "Admin"), now));
            Assert.Null(control.Review(fixture.ProgramId, 1, reviewId, "accept", "Ok", Uuid.CreateVersion4(), "Reviewer", now));
            Assert.Null(control.Approve(fixture.ProgramId, 1, Uuid.CreateVersion4(), reviewId,
                DateOnly.FromDateTime(now.UtcDateTime), "Ready", new HashSet<Uuid>(), Uuid.CreateVersion4(), "Approver", now,
                verifiedPersonOwner: new ControlPersonOwner(fixture.PersonId, [])));
            return Result.Success;
        });
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.TenantId, fixture.PersonId, Uuid.CreateVersion4(),
            TestContext.Current.CancellationToken);
        await PersonLinkProcess.LinkAsync(fixture.Provider, fixture.TenantId, fixture.PersonId, fixture.LeadUserId,
            TestContext.Current.CancellationToken);
        var plan = (await fixture.AsAsync(fixture.LeadUserId, new DefineControlEvaluationPlan(fixture.TenantId,
            fixture.ProgramId, controlId, ControlVersionIds.Initial(controlId), 0, "Independent test.", Steps, true))).Value;
        var evaluationId = Uuid.CreateVersion4();

        // Act
        await fixture.Scenario(fixture.LeadUserId)
            .When(new StartControlEvaluation(evaluationId, fixture.TenantId, fixture.ProgramId, controlId,
                plan.PlanVersionId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Forbidden);

        // Assert
        Assert.Null((await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new ControlEvaluation(fixture.TenantId, evaluationId))).Started);
    }

    [Fact]
    public async Task ShouldNotDisclosePlanGivenDifferentTenantOrControl()
    {
        // Arrange
        var fixture = await OperationsFixture.CreateAsync();
        var plan = await fixture.GetOrDefineEvaluationPlanAsync();

        // Act
        // Assert
        await fixture.Scenario(fixture.OutsiderUserId)
            .When(new GetControlEvaluationPlanVersion(Uuid.CreateVersion4(), fixture.ProgramId,
                fixture.ControlId, plan.PlanVersionId), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
        await fixture.Scenario(fixture.OutsiderUserId)
            .When(new ListControlEvaluationPlanVersions(fixture.TenantId, fixture.ProgramId,
                Uuid.CreateVersion4()), TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.NotFound);
    }
}
