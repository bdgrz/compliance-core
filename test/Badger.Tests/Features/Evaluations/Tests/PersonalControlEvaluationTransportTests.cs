using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evaluations.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Aggregates;
namespace Badger.Tests.Features.Evaluations.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalControlEvaluationTransportTests
{
    [Theory]
    [InlineData("submit", "direct")]
    [InlineData("submit", "mcp")]
    [InlineData("review", "direct")]
    [InlineData("review", "mcp")]
    [InlineData("submit", "http")]
    [InlineData("review", "http")]
    public async Task ShouldEnforcePersonalTransportGivenValidControlEvaluationDecision(string operation, string transport)
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var evaluation = await ControlEvaluationTests.RecordAllAsync(source, await ControlEvaluationTests.StartAsync(source));
        if (operation == "review")
            evaluation = await source.AsAsync(source.OwnerUserId, ControlEvaluationTests.Submit(source, evaluation));
        await using var provider = await PersonalReadinessClosureTransportTests.ComposeAsync(source.Provider,
            source.TenantId, source.ProgramId, source.Permissions);
        var before = await NativeFacts.CountAsync(provider, source.TenantId, ControlEvaluation.Area);
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();
        var actor = operation == "submit" ? source.OwnerUserId : source.ApproverUserId;
        var context = PersonalReadinessClosureTransportTests.Context(actor, transport);

        // Act
        var result = operation == "submit"
            ? await bus.DispatchAsync(ControlEvaluationTests.Submit(source, evaluation), context, CancellationToken.None)
            : await bus.DispatchAsync(ControlEvaluationTests.Review(source, evaluation, "accepted"), context, CancellationToken.None);
        var after = await NativeFacts.CountAsync(provider, source.TenantId, ControlEvaluation.Area);

        // Assert
        if (transport == "http")
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(evaluation.Revision + 1, result.Value.Revision);
            Assert.Equal(source.Member(actor), operation == "submit" ? result.Value.EvaluatorMemberId : result.Value.LatestReview!.ReviewerMemberId);
            Assert.True(after > before);
        }
        else
        {
            Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
            Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
            Assert.Equal(before, after);
        }
    }
    [Theory]
    [InlineData("evaluator", "Only the evaluator may record this evaluation.")]
    [InlineData("manager", "Only a Compliance Lead or Org Admin for the program may review an evaluation.")]
    [InlineData("self", "The evaluator cannot review their own evaluation without an approved, active separation-of-duties waiver.")]
    public async Task ShouldPreserveEvaluationAuthorityGivenNativeHttpConflictingActor(string refusal, string message)
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var evaluator = refusal == "self" ? source.LeadUserId : source.OwnerUserId;
        var evaluation = await ControlEvaluationTests.RecordAllAsync(source, await ControlEvaluationTests.StartAsync(source, evaluator), evaluator);
        if (refusal != "evaluator")
            evaluation = await source.AsAsync(evaluator, ControlEvaluationTests.Submit(source, evaluation));
        await using var provider = await PersonalReadinessClosureTransportTests.ComposeAsync(source.Provider,
            source.TenantId, source.ProgramId, source.Permissions);
        var before = await NativeFacts.CountAsync(provider, source.TenantId, ControlEvaluation.Area);

        // Act
        var result = refusal == "evaluator"
            ? await HttpAsync(provider, source.OutsiderUserId, ControlEvaluationTests.Submit(source, evaluation), RequestErrorKind.Forbidden)
            : await HttpAsync(provider, evaluator, ControlEvaluationTests.Review(source, evaluation, "accepted"), RequestErrorKind.Forbidden);
        var after = await NativeFacts.CountAsync(provider, source.TenantId, ControlEvaluation.Area);

        // Assert
        Assert.Equal(message, result.Error!.Message);
        Assert.Equal(before, after);
    }

    internal static Task<Result<T>> HttpAsync<T>(IServiceProvider provider, Uuid actor,
        IRequest<T> request, RequestErrorKind? expectedFailure = null) =>
        PersonalOccurrenceProofTransportTests.HttpAsync(provider, actor, request, expectedFailure);

}
