using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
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
using Badger.Tests.Features.Evaluations.Tests;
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
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Commands;
using Badger.Features.Risks.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Risks.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalRiskSignoffTransportTests
{
    [Theory]
    [InlineData("treatment", "direct")]
    [InlineData("treatment", "mcp")]
    [InlineData("submit", "direct")]
    [InlineData("submit", "mcp")]
    [InlineData("completion", "direct")]
    [InlineData("completion", "mcp")]
    public async Task ShouldRefusePersonalRiskSignoffGivenNonHttpInvocation(string action, string transport)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, transport);
        var retained = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Equal(before.CommittedStreamPosition, retained.CommittedStreamPosition);
        Assert.Equal(before.Revision, retained.Revision);
    }

    [Theory]
    [InlineData("treatment")]
    [InlineData("submit")]
    [InlineData("completion")]
    public async Task ShouldRetainAttributedRiskSignoffGivenNativeHttp(string action)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, "http");
        var retained = await fixture.ReadAsync();

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        var expectedFacts = action == "completion" ? 2UL : 1UL;
        Assert.Equal(before.CommittedStreamPosition + expectedFacts, retained.CommittedStreamPosition);
        Assert.Equal(before.Revision + (long)expectedFacts, retained.Revision);
        var view = retained.View;
        var expected = RbacIds.Member(fixture.Source.TenantId, fixture.Actor).ToString();
        if (action == "treatment")
        {
            var treatment = Assert.Single(view.ControlTreatments);
            Assert.Equal(expected, treatment.ReviewedBy!.Id);
            Assert.Equal("accepted", treatment.Status);
            Assert.Equal(fixture.Source.ControlVersionId, treatment.ControlVersionId);
        }
        else
        {
            var treatment = Assert.Single(view.TreatmentActions);
            var completion = Assert.Single(treatment.Completions);
            Assert.Equal([fixture.Evidence], completion.EvidenceRequestIds);
            if (action == "submit")
            {
                Assert.Equal(expected, completion.SubmittedBy.Id);
                Assert.Null(completion.ReviewOutcome);
                Assert.Equal("completion_submitted", treatment.Status);
            }
            else
            {
                Assert.Equal(expected, completion.ReviewedBy!.Id);
                Assert.Equal("accept", completion.ReviewOutcome);
                Assert.Equal("completed", treatment.Status);
            }
        }
    }

    [Theory]
    [InlineData("treatment", "proposer", "A control treatment proposer cannot review their own assertion.")]
    [InlineData("completion", "submitter", "Only the assigned reviewer may review this completion.")]
    [InlineData("completion", "owner", "Only the assigned reviewer may review this completion.")]
    [InlineData("completion", "submitter_missing_waiver", "The separation-of-duties waiver is not active for this member and completion.")]
    [InlineData("completion", "owner_missing_waiver", "The separation-of-duties waiver is not active for this member and completion.")]
    [InlineData("completion", "unassigned", "Only the assigned reviewer may review this completion.")]
    public async Task ShouldPreserveRiskParticipantSeparationGivenNativeHttp(string action, string conflict, string message)
    {
        // Arrange
        await using var fixture = await Fixture.CreateAsync(action);
        await fixture.UseConflictingActorAsync(conflict);
        var before = await fixture.ReadAsync();

        // Act
        var result = await fixture.DecideAsync(action, "http");
        var retained = await fixture.ReadAsync();

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Equal(message, result.Error?.Message);
        Assert.Equal(before.CommittedStreamPosition, retained.CommittedStreamPosition);
    }

    internal static async Task<Result> HttpAsync(IServiceProvider provider, Uuid user, IRequest request,
        RequestErrorKind? expectedFailure = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(user), Invocation("http")), CancellationToken.None);
        if (expectedFailure is { } kind)
            Assert.Equal(kind, result.Error?.Kind);
        else
            Assert.True(result.IsSuccess, result.Error?.Message);
        return result;
    }

    internal static async Task<Result<T>> HttpAsync<T>(IServiceProvider provider, Uuid user, IRequest<T> request,
        RequestErrorKind? expectedFailure = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            new RequestDispatchContext(ProgramManagementServices.Actor(user), Invocation("http")), CancellationToken.None);
        if (expectedFailure is { } kind)
            Assert.Equal(kind, result.Error?.Kind);
        else
            Assert.True(result.IsSuccess, result.Error?.Message);
        if (result.IsSuccess && request is ReviewRiskTreatmentActionCompletion review)
        {
            var process = await RiskActionProcesses.RunAsync(provider, review.TenantId, review.CommandId);
            Assert.Equal(ProcessState.Completed, process.State);
        }
        return result;
    }

    static RequestInvocation Invocation(string transport) => transport switch
    {
        "mcp" => new McpInvocation("synthetic.risk.signoff"),
        "direct" => new DirectInvocation(),
        _ => new HttpInvocation("POST", "/synthetic/risk/signoff", "/synthetic/risk/signoff", "synthetic")
    };

    sealed class Fixture(RiskGovernanceHandlerTests.Fixture source, ServiceProvider provider, string actionKind) : IAsyncDisposable
    {
        public RiskGovernanceHandlerTests.Fixture Source { get; } = source;
        Uuid _id;
        Uuid _evidence;
        Uuid _worker;
        Uuid? _missingWaiver;
        public Uuid Actor { get; private set; }
        public Uuid Evidence => _evidence;

        public static async Task<Fixture> CreateAsync(string action)
        {
            var source = await RiskGovernanceHandlerTests.Fixture.CreateAsync("mitigate");
            var fixture = new Fixture(source, await AttestRiskManagementWriteWallTests.ComposeAsync(source), action)
            {
                Actor = action == "submit" ? source.AssessorUserId : source.ApproverUserId
            };
            if (action == "treatment")
            {
                var proposal = await source.Scenario(source.AssessorUserId).When(new ProposeRiskControlTreatment(Uuid.CreateVersion4(),
                    source.TenantId, source.ProgramId, source.RiskId, 0, source.ControlId, source.ControlVersionId,
                    "Current approved control mitigates risk.")).ExpectSuccess();
                fixture._id = proposal.Value.TreatmentId;
            }
            else
            {
                var worker = await source.SeedMemberAsync();
                fixture._worker = worker.UserId;
                fixture._evidence = await source.SeedEvidenceAsync(true, worker);
                var added = await source.Scenario(source.AssessorUserId)
                    .When(source.AddAction(worker, [fixture._evidence], 0)).ExpectSuccess();
                fixture._id = added.Value.ActionId;
                if (action == "completion")
                {
                    var submission = await HttpAsync(source.Provider, source.AssessorUserId,
                        source.Submit(fixture._id, 1, [fixture._evidence]));
                    await source.AssignReviewAsync(submission.Value.SubmissionId);
                }
            }
            return fixture;
        }

        public Task UseConflictingActorAsync(string conflict)
        {
            Actor = conflict.StartsWith("owner", StringComparison.Ordinal) ? _worker : Source.AssessorUserId;
            if (conflict.EndsWith("missing_waiver", StringComparison.Ordinal))
                _missingWaiver = Uuid.CreateVersion4();
            return Task.CompletedTask;
        }

        public async Task<Result> DecideAsync(string action, string transport)
        {
            await using var scope = provider.CreateAsyncScope();
            var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
            var context = new RequestDispatchContext(ProgramManagementServices.Actor(Actor), Invocation(transport));
            if (action == "submit")
            {
                var result = await bus.DispatchAsync(Source.Submit(_id, 1, [_evidence]), context, CancellationToken.None);
                return result.IsSuccess ? Result.Success : Result.Failure(result.Error);
            }
            if (action == "treatment")
                return await bus.DispatchAsync(Source.ReviewTreatment(_id, "accept"), context, CancellationToken.None);
            var review = Source.ReviewAction(_id, 2, "accept") with { SeparationOfDutiesWaiverId = _missingWaiver };
            var reviewed = await bus.DispatchAsync(review, context, CancellationToken.None);
            if (!reviewed.IsSuccess)
                return Result.Failure(reviewed.Error);
            var process = await RiskActionProcesses.RunAsync(provider, Source.TenantId, review.CommandId);
            Assert.Equal(ProcessState.Completed, process.State);
            return Result.Success;
        }

        public async Task<SignoffSnapshot> ReadAsync()
        {
            await using var scope = provider.CreateAsyncScope();
            var reader = scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            var snapshot = await scope.ServiceProvider.GetRequiredService<RiskGovernanceReader>()
                .ReadRiskAsync(Source.TenantId, Source.ProgramId, Source.RiskId);
            var view = snapshot.View(Source.RiskId, [], DateOnly.FromDateTime(DateTime.UtcNow));
            if (actionKind == "treatment")
            {
                var line = await reader.HydrateAsync(new RiskTreatmentAssertion(Source.TenantId, Source.ProgramId,
                    Source.RiskId, Source.ControlId));
                return new SignoffSnapshot(line.CommittedStreamPosition, line.Revision, view);
            }
            var action = await reader.HydrateAsync(new RiskTreatmentAction(Source.TenantId, Source.ProgramId,
                Source.RiskId, _id));
            return new SignoffSnapshot(action.CommittedStreamPosition, action.Revision, view);
        }

        public sealed record SignoffSnapshot(ulong CommittedStreamPosition, long Revision, RiskGovernanceView View);

        public async ValueTask DisposeAsync()
        {
            await provider.DisposeAsync();
            await Source.Provider.DisposeAsync();
        }
    }
}
