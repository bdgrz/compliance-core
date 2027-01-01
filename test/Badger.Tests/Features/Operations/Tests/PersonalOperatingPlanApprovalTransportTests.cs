using Badger.Tests.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.ControlMappings.Tests;
using Badger.Tests.Features.Evidence.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Providers.Aggregates;
namespace Badger.Tests.Features.Operations.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalOperatingPlanApprovalTransportTests
{
    [Theory]
    [InlineData("direct")]
    [InlineData("mcp")]
    [InlineData("http")]
    public async Task ShouldEnforcePersonalTransportGivenValidOperatingPlanApproval(string transport)
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var proposed = await source.ProposeAsync(0);
        await using var provider = await PersonalReadinessClosureTransportTests.ComposeAsync(source.Provider,
            source.TenantId, source.ProgramId, source.Permissions);
        var before = await ProgramManagementServices.HydrateAsync(provider, new ControlOperatingPlan(source.TenantId, source.ProgramId, source.ControlId));
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new ApproveControlOperatingPlan(Uuid.CreateVersion4(), source.TenantId, source.ProgramId,
                source.ControlId, proposed.Revision, proposed.PlanVersionId, "Approve independently."),
            PersonalReadinessClosureTransportTests.Context(source.ApproverUserId, transport), CancellationToken.None);
        var after = await ProgramManagementServices.HydrateAsync(provider, new ControlOperatingPlan(source.TenantId, source.ProgramId, source.ControlId));

        // Assert
        if (transport == "http")
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            Assert.Equal("approved", result.Value.Status);
            Assert.Equal(source.ApproverMemberId.ToString(), result.Value.ApprovedBy!.Id);
            Assert.True(after.CommittedStreamPosition > before.CommittedStreamPosition);
        }
        else
        {
            Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
            Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
            Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
            Assert.Equal(proposed.PlanVersionId, after.PendingPlanVersionId);
        }
    }
    [Fact]
    public async Task ShouldPreserveProposerSeparationGivenNativeHttpApproval()
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var proposed = await source.ProposeAsync(0);
        await using var provider = await PersonalReadinessClosureTransportTests.ComposeAsync(source.Provider,
            source.TenantId, source.ProgramId, source.Permissions);
        var before = await ProgramManagementServices.HydrateAsync(provider, new ControlOperatingPlan(source.TenantId, source.ProgramId, source.ControlId));

        // Act
        var result = await HttpAsync(provider, source.LeadUserId, new ApproveControlOperatingPlan(Uuid.CreateVersion4(),
            source.TenantId, source.ProgramId, source.ControlId, proposed.Revision, proposed.PlanVersionId, "Self approval."), RequestErrorKind.Forbidden);
        var after = await ProgramManagementServices.HydrateAsync(provider, new ControlOperatingPlan(source.TenantId, source.ProgramId, source.ControlId));

        // Assert
        Assert.Equal("The member who proposed an operating plan cannot approve it.", result.Error!.Message);
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    internal static Task<Result<T>> HttpAsync<T>(IServiceProvider provider, Uuid actor,
        IRequest<T> request, RequestErrorKind? expectedFailure = null) =>
        PersonalOccurrenceProofTransportTests.HttpAsync(provider, actor, request, expectedFailure);

}
