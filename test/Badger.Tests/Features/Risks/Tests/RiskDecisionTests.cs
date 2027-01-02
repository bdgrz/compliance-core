using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Badger.Features.AccessControl.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Rules;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Risks.Tests;

/// <summary>A residual assessment or acceptance is recorded only while its owners hold the facts it relies on.</summary>
public sealed class RiskDecisionTests
{
    [Theory]
    [InlineData("method")]
    [InlineData("trigger")]
    [InlineData("owner")]
    public async Task ShouldRefuseResidualAssessmentGivenReliedFactChangedAfterRequest(string change)
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        var request = fixture.Residual(2);
        await fixture.Scenario(fixture.AssessorUserId).When(request, TestContext.Current.CancellationToken).ExpectSuccess();
        await ChangeAsync(fixture, change);

        // Act
        var process = await RiskDecisionProcesses.RunAsync(provider, fixture.TenantId, fixture.RiskId, request.CommandId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ProcessState.Aborted, process.State);
        var evaluation = await fixture.EvaluationAsync();
        Assert.Equal(2, evaluation.Revision);
        Assert.DoesNotContain(evaluation.Assessments, item => item.Phase == RiskEvaluation.Residual);
        await AssertRefusedAndReleasedAsync(fixture, request.CommandId);
    }

    [Theory]
    [InlineData("method")]
    [InlineData("trigger")]
    [InlineData("owner")]
    public async Task ShouldRefuseAcceptanceGivenReliedFactChangedAfterRequest(string change)
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        var residual = await fixture.RecordResidualAsync(2);
        var request = fixture.Accept(residual.AssessmentId, null);
        await fixture.AcceptHttpAsync(request, fixture.ApproverUserId);
        await ChangeAsync(fixture, change);

        // Act
        await RiskDecisionProcesses.RunAsync(provider, fixture.TenantId, fixture.RiskId, request.CommandId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty((await fixture.EvaluationAsync()).Acceptances);
        await AssertRefusedAndReleasedAsync(fixture, request.CommandId);
    }

    [Fact]
    public async Task ShouldRefuseResidualAssessmentGivenControlTreatmentRetiredAfterRequest()
    {
        // Arrange
        var (fixture, treatmentId) = await MitigatedAsync();
        await using var provider = fixture.Provider;
        var request = fixture.Residual(2);
        await fixture.Scenario(fixture.AssessorUserId).When(request, TestContext.Current.CancellationToken).ExpectSuccess();
        await fixture.Scenario(fixture.AssessorUserId).When(Retire(fixture, treatmentId),
            TestContext.Current.CancellationToken).ExpectSuccess();

        // Act
        await RiskDecisionProcesses.RunAsync(provider, fixture.TenantId, fixture.RiskId, request.CommandId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(2, (await fixture.EvaluationAsync()).Revision);
        await AssertRefusedAndReleasedAsync(fixture, request.CommandId);
    }

    [Fact]
    public async Task ShouldRefuseOwnerChangesUntilDecisionIsRecordedGivenHeldFacts()
    {
        // Arrange
        var (fixture, treatmentId) = await MitigatedAsync();
        await using var provider = fixture.Provider;
        await SeedProgramAsync(fixture);
        var request = fixture.Residual(2);
        await fixture.Scenario(fixture.AssessorUserId).When(request, TestContext.Current.CancellationToken).ExpectSuccess();
        foreach (var receiver in new[]
                 {
                     nameof(AuthorizeRiskMethodDecisionUse), nameof(AuthorizeRiskGovernanceDecisionUse),
                     nameof(AuthorizeRiskTreatmentDecisionUse),
                 })
            Assert.True((await RiskDecisionProcesses.SendAsync(provider, fixture.TenantId, fixture.RiskId,
                request.CommandId, "acquire", receiver, TestContext.Current.CancellationToken)).IsSuccess);

        // Act
        await fixture.Scenario(fixture.AssessorUserId).When(Publish(fixture), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AssessorUserId).When(await AssignAsync(fixture), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System).When(Trigger(fixture), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AssessorUserId).When(Retire(fixture, treatmentId),
            TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);
        var process = await RiskDecisionProcesses.RunAsync(provider, fixture.TenantId, fixture.RiskId, request.CommandId,
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(ProcessState.Completed, process.State);
        Assert.Contains((await fixture.EvaluationAsync()).Assessments, item => item.AssessmentId == request.CommandId);
        await fixture.Scenario(fixture.AssessorUserId).When(Publish(fixture), TestContext.Current.CancellationToken)
            .ExpectSuccess();
        await fixture.Scenario(fixture.AssessorUserId).When(Retire(fixture, treatmentId),
            TestContext.Current.CancellationToken).ExpectSuccess();
    }

    [Fact]
    public async Task ShouldRefuseOtherEvaluationChangesGivenPendingDecision()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        await fixture.Scenario(fixture.AssessorUserId).When(fixture.Residual(2), TestContext.Current.CancellationToken)
            .ExpectSuccess();
        var before = await OwnerAsync(fixture);

        // Act
        await fixture.Scenario(fixture.AssessorUserId).When(fixture.Residual(2), TestContext.Current.CancellationToken)
            .ExpectFailure(RequestErrorKind.Conflict);
        await fixture.Scenario(fixture.AssessorUserId).When(Assess(fixture, RiskEvaluation.Target),
            TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(before.CommittedStreamPosition, (await OwnerAsync(fixture)).CommittedStreamPosition);
    }

    [Fact]
    public async Task ShouldRefuseResidualPhaseGivenDirectAssessment()
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        var before = await OwnerAsync(fixture);

        // Act
        await fixture.Scenario(fixture.AssessorUserId).When(Assess(fixture, RiskEvaluation.Residual),
            TestContext.Current.CancellationToken).ExpectFailure(RequestErrorKind.Validation);

        // Assert
        Assert.Equal(before.CommittedStreamPosition, (await OwnerAsync(fixture)).CommittedStreamPosition);
    }

    static async Task ChangeAsync(RiskGovernanceHandlerTests.Fixture fixture, string change)
    {
        switch (change)
        {
            case "method":
                await SeedProgramAsync(fixture);
                await fixture.Scenario(fixture.AssessorUserId).When(Publish(fixture)).ExpectSuccess();
                break;
            case "trigger":
                await RequestScenario.For(fixture.Provider).GivenActor(RequestActor.System).When(Trigger(fixture)).ExpectSuccess();
                break;
            default:
                await fixture.Scenario(fixture.AssessorUserId).When(await AssignAsync(fixture)).ExpectSuccess();
                break;
        }
    }

    static async Task AssertRefusedAndReleasedAsync(RiskGovernanceHandlerTests.Fixture fixture, Uuid decisionId)
    {
        var decision = (await OwnerAsync(fixture)).LatestDecision!.ToView();
        Assert.Equal(decisionId, decision.DecisionId);
        Assert.Equal("refused", decision.Status);
        Assert.Contains("changed", decision.Reason, StringComparison.Ordinal);
        Assert.False((await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new RiskMethod(fixture.TenantId, fixture.ProgramId))).Uses.HasActiveUse);
        Assert.False((await ProgramManagementServices.HydrateAsync(fixture.Provider,
            new RiskGovernance(fixture.TenantId, fixture.ProgramId, fixture.RiskId))).Uses.HasActiveUse);
    }

    static async Task<(RiskGovernanceHandlerTests.Fixture Fixture, Uuid TreatmentId)> MitigatedAsync()
    {
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
        var proposed = await fixture.Scenario(fixture.AssessorUserId).When(new ProposeRiskControlTreatment(
            Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId, 0, fixture.ControlId,
            fixture.ControlVersionId, "Lowers likelihood.")).ExpectSuccess();
        await PersonalRiskSignoffTransportTests.HttpAsync(fixture.Provider, fixture.ApproverUserId,
            fixture.ReviewTreatment(proposed.Value.TreatmentId, "accept"));
        return (fixture, proposed.Value.TreatmentId);
    }

    static Task SeedProgramAsync(RiskGovernanceHandlerTests.Fixture fixture) => ProgramManagementServices.SeedAsync(
        fixture.Provider, new ProgramRules(fixture.TenantId, fixture.ProgramId), program =>
        {
            Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                RbacIds.Member(fixture.TenantId, fixture.AssessorUserId), "Administrator", DateTimeOffset.UtcNow));
            return Result.Success;
        });

    static Task<RiskEvaluation> OwnerAsync(RiskGovernanceHandlerTests.Fixture fixture) =>
        ProgramManagementServices.HydrateAsync(fixture.Provider, new RiskEvaluation(fixture.TenantId, fixture.RiskId));

    static async Task<AssignRiskOwner> AssignAsync(RiskGovernanceHandlerTests.Fixture fixture) => new(
        Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId, 0,
        await fixture.SeedPersonAsync(Uuid.CreateVersion4()), "Owns the relationship.");

    static PublishRiskMethodVersion Publish(RiskGovernanceHandlerTests.Fixture fixture) => new(fixture.TenantId,
        fixture.ProgramId, 1, RiskMethodTestData.Scale(), RiskMethodTestData.Scale(), 3);

    static RaiseRiskReassessmentTriggers Trigger(RiskGovernanceHandlerTests.Fixture fixture) => new(Uuid.CreateVersion4(),
        fixture.TenantId, fixture.ProgramId, "method_changed", "risk-method-version:2", DateTimeOffset.UtcNow,
        Uuid.CreateVersion4(), fixture.RiskId);

    static RetireRiskControlTreatment Retire(RiskGovernanceHandlerTests.Fixture fixture, Uuid treatmentId) => new(
        Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId, treatmentId, 2, "No longer operated.");

    static RecordRiskAssessment Assess(RiskGovernanceHandlerTests.Fixture fixture, string phase) => new(
        Uuid.CreateVersion4(), fixture.TenantId, fixture.ProgramId, fixture.RiskId, 2, 1, phase, 2, 2, "Direct.");
}
