using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.Readiness.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalReadinessAnnotationTransportTests
{
    [Theory]
    [InlineData("direct")]
    [InlineData("mcp")]
    [InlineData("http")]
    public async Task ShouldRequirePersonalFeedbackGivenRetainedAssessmentGap(string transport)
    {
        // Arrange
        var source = await ReadinessAssessmentHandlerTests.Fixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var assessment = await source.RunAsync();
        var gap = assessment.Gaps[0];
        await using var provider = await PersonalReadinessClosureTransportTests.ComposeAsync(source.Provider, source.TenantId, source.ProgramId);
        var before = await ProgramManagementServices.HydrateAsync(provider, new ReadinessGapPlan(source.TenantId, source.ProgramId, assessment.Gaps[0].GapId));
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new AnnotateReadinessGap(Uuid.CreateVersion4(), source.TenantId, source.ProgramId, assessment.AssessmentId, gap.GapId, 0, "Consider quarterly review."),
            PersonalReadinessClosureTransportTests.Context(source.DeciderUserId, transport), CancellationToken.None);
        var after = await ProgramManagementServices.HydrateAsync(provider, new ReadinessGapPlan(source.TenantId, source.ProgramId, assessment.Gaps[0].GapId));

        // Assert
        if (transport == "http")
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal(before.CommittedStreamPosition + 1, after.CommittedStreamPosition);
            var readiness = scope.ServiceProvider.GetRequiredService<ReadinessReader>();
            var program = await readiness.ReadProgramAsync(source.TenantId, source.ProgramId,
                TestContext.Current.CancellationToken);
            Assert.Equal(result.Value, Assert.Single((await readiness.ReadAnnotationsAsync(source.TenantId,
                program, assessment.AssessmentId, TestContext.Current.CancellationToken))!));
            Assert.Equal(RbacIds.Member(source.TenantId, source.DeciderUserId), result.Value.AuthorMemberId);
            Assert.Equal(result.Value.AuthorMemberId.ToString(), result.Value.AuthoredBy.Id);
            Assert.Equal(gap.GapId, result.Value.GapId);
            Assert.Equal(assessment.AssessmentId, result.Value.AssessmentId);
            Assert.Null(program.DecisionOf(assessment.AssessmentId));
        }
        else
        {
            Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
            Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
            Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
        }
    }
    internal static async Task<Result<ReadinessAnnotationView>> HttpAsync(IServiceProvider provider, Uuid user,
        AnnotateReadinessGap request, RequestErrorKind? expectedFailure = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            PersonalReadinessClosureTransportTests.Context(user, "http"), CancellationToken.None);
        if (expectedFailure is { } kind)
            Assert.Equal(kind, result.Error?.Kind);
        else
            Assert.True(result.IsSuccess, result.Error?.Message);
        return result;
    }

    [Theory]
    [InlineData("gap", RequestErrorKind.NotFound, "The readiness gap was not found.")]
    [InlineData("revision", RequestErrorKind.Conflict, "The readiness gap plan changed. Current revision: 0. Reload it and retry.")]
    [InlineData("grant", RequestErrorKind.Forbidden, "The actor may not manage this program.")]
    public async Task ShouldPreserveSourceRefusalGivenNativeHttpFeedback(string fault, RequestErrorKind kind, string message)
    {
        // Arrange
        var source = await ReadinessAssessmentHandlerTests.Fixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var assessment = await source.RunAsync();
        await using var provider = await PersonalReadinessClosureTransportTests.ComposeAsync(source.Provider, source.TenantId, source.ProgramId,
            new RecordingPermissionAuthorizer(fault != "grant"));
        var before = await ProgramManagementServices.HydrateAsync(provider, new ReadinessGapPlan(source.TenantId, source.ProgramId, assessment.Gaps[0].GapId));

        // Act
        var result = await HttpAsync(provider, source.DeciderUserId, new AnnotateReadinessGap(Uuid.CreateVersion4(), source.TenantId, source.ProgramId,
            assessment.AssessmentId, fault == "gap" ? Uuid.CreateVersion4() : assessment.Gaps[0].GapId, fault == "revision" ? 2 : 0, "Consider review."), kind);

        // Assert
        Assert.Equal(message, result.Error?.Message);
        Assert.Equal(before.CommittedStreamPosition, (await ProgramManagementServices.HydrateAsync(provider,
            new ReadinessGapPlan(source.TenantId, source.ProgramId, assessment.Gaps[0].GapId))).CommittedStreamPosition);
    }

}
