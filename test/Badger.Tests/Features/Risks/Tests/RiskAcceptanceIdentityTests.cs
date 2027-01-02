using Cntryl.Portia;
using Badger.Features.Risks.Aggregates;
using Badger.Tests.Testing;
namespace Badger.Tests.Features.Risks.Tests;

public sealed class RiskAcceptanceIdentityTests
{
    [Theory]
    [InlineData("rationale")]
    [InlineData("expiry")]
    [InlineData("actor")]
    [InlineData("revision")]
    [InlineData("waiver")]
    public async Task ShouldBindAllOriginalAcceptanceFieldsGivenRecordedAcceptance(string change)
    {
        // Arrange
        var fixture = await RiskGovernanceHandlerTests.Fixture.CreateAsync("accept");
        await using var provider = fixture.Provider;
        var residual = await fixture.RecordResidualAsync(2);
        var request = fixture.Accept(residual.AssessmentId, null);
        var original = await fixture.AcceptHttpAsync(request, fixture.ApproverUserId);
        await RiskDecisionProcesses.RunAsync(provider, fixture.TenantId, fixture.RiskId, request.CommandId,
            TestContext.Current.CancellationToken);
        var before = await ProgramManagementServices.HydrateAsync(provider,
            new RiskEvaluation(fixture.TenantId, fixture.RiskId));

        // Act
        var replayed = await fixture.AcceptHttpAsync(request, fixture.ApproverUserId);
        await fixture.AcceptHttpAsync(request with
        {
            Rationale = change == "rationale" ? "Changed acceptance" : request.Rationale,
            ExpiresAt = change == "expiry" ? request.ExpiresAt.AddDays(1) : request.ExpiresAt,
            ExpectedRevision = change == "revision" ? 4 : request.ExpectedRevision,
            SeparationOfDutiesWaiverId = change == "waiver" ? Uuid.CreateVersion4() : null,
        }, change == "actor" ? fixture.AssessorUserId : fixture.ApproverUserId, RequestErrorKind.Conflict);

        // Assert
        Assert.Equal(original.Value, replayed.Value);
        var acceptance = Assert.Single((await fixture.EvaluationAsync()).Acceptances);
        Assert.Equal(request.CommandId, acceptance.AcceptanceId);
        Assert.Equal(request.Rationale, acceptance.Rationale);
        var after = await ProgramManagementServices.HydrateAsync(provider,
            new RiskEvaluation(fixture.TenantId, fixture.RiskId));
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }
}
