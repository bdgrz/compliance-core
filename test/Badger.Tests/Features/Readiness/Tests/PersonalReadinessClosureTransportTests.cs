using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Programs.Rules;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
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
using Badger.Tests.Features.Processes.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Commands;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Readers;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Features.Readiness.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class PersonalReadinessClosureTransportTests
{
    [Theory]
    [InlineData("direct")]
    [InlineData("mcp")]
    public async Task ShouldRefuseReadinessSignOffGivenNonHttpInvocation(string transport)
    {
        // Arrange
        var source = await ReadinessAssessmentHandlerTests.Fixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var assessment = await source.RunAsync();
        await using var provider = await ComposeAsync(source.Provider, source.TenantId, source.ProgramId);
        var before = await ProgramManagementServices.HydrateAsync(provider, new ProgramReadiness(source.TenantId, source.ProgramId));
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            new DecideReadiness(Uuid.CreateVersion4(), source.TenantId, source.ProgramId, assessment.AssessmentId,
                assessment.Revision, "do_not_proceed", "Keep remediating the retained gaps."),
            Context(source.DeciderUserId, transport), CancellationToken.None);
        var after = await ProgramManagementServices.HydrateAsync(provider, new ProgramReadiness(source.TenantId, source.ProgramId));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Null(after.DecisionOf(assessment.AssessmentId));
        Assert.Equal(before.CommittedStreamPosition, after.CommittedStreamPosition);
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("mcp")]
    public async Task ShouldRefuseFindingVerificationGivenNonHttpInvocation(string transport)
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var finding = await ProposedAsync(source, source.LeadUserId,
            await FindingTests.RaiseWithCompletedActionAsync(source));
        await using var provider = await ComposeAsync(source.Provider, source.TenantId, source.ProgramId);
        var before = await ProgramManagementServices.HydrateAsync(provider,
            new FindingAggregate(source.TenantId, source.ProgramId, finding.FindingId));
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(
            source.ReviewOf(finding), Context(source.ApproverUserId, transport), CancellationToken.None);
        var after = await ProgramManagementServices.HydrateAsync(provider,
            new FindingAggregate(source.TenantId, source.ProgramId, finding.FindingId));

        // Assert
        Assert.Equal(RequestErrorKind.Forbidden, result.Error?.Kind);
        Assert.Contains("personal HTTP", result.Error!.Message, StringComparison.Ordinal);
        Assert.Null(after.Closed);
        Assert.Null(after.PendingClosure);
        Assert.Equal(before.Version, after.Version);
    }

    [Fact]
    public async Task ShouldRetainAttributedReadinessSignOffGivenNativeHttp()
    {
        // Arrange
        var source = await ReadinessAssessmentHandlerTests.Fixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var assessment = await source.RunAsync();
        await using var provider = await ComposeAsync(source.Provider, source.TenantId, source.ProgramId);
        await using var scope = provider.CreateAsyncScope();

        // Act
        var result = await DecideHttpAsync(provider, source.DeciderUserId,
            new DecideReadiness(Uuid.CreateVersion4(), source.TenantId, source.ProgramId, assessment.AssessmentId,
                assessment.Revision, "do_not_proceed", "Continue remediation."));
        var retained = await ProgramManagementServices.HydrateAsync(provider, new ProgramReadiness(source.TenantId, source.ProgramId));

        // Assert
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(result.Value, await scope.ServiceProvider.GetRequiredService<ReadinessReader>()
            .ReadDecisionAsync(source.TenantId, retained, assessment.AssessmentId, TestContext.Current.CancellationToken));
        Assert.Equal(RbacIds.Member(source.TenantId, source.DeciderUserId), result.Value.DeciderMemberId);
    }

    [Fact]
    public async Task ShouldRetainAttributedFindingClosureGivenNativeHttp()
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var finding = await ProposedAsync(source, source.LeadUserId,
            await FindingTests.RaiseWithCompletedActionAsync(source));
        await using var provider = await ComposeAsync(source.Provider, source.TenantId, source.ProgramId);
        await using var scope = provider.CreateAsyncScope();

        var request = source.ReviewOf(finding);

        // Act
        var accepted = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            Context(source.ApproverUserId, "http"), CancellationToken.None);
        var run = await FindingProcesses.RunClosureAsync(provider, source.TenantId, source.ProgramId, finding.FindingId,
            request.CommandId, TestContext.Current.CancellationToken);
        var retained = await ProgramManagementServices.HydrateAsync(provider,
            new FindingAggregate(source.TenantId, source.ProgramId, finding.FindingId));
        var view = await scope.ServiceProvider.GetRequiredService<FindingReader>().ReadViewAsync(source.TenantId,
            source.ProgramId, finding.FindingId, DateTimeOffset.UtcNow, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(accepted.IsSuccess, accepted.Error?.Message);
        Assert.Equal(ProcessState.Completed, run.State);
        Assert.Equal("closed", view!.Status);
        Assert.Equal(source.ApproverMemberId, view.Closure!.CloserMemberId);
        var expectedClosure = Assert.IsType<FindingClosureView>(view.Closure);
        var retainedClosure = await scope.ServiceProvider.GetRequiredService<IImmutableContentStore>()
            .ReadJsonAsync<FindingClosureView>(source.TenantId.ToString(), retained.Closed!.ClosureContent,
                TestContext.Current.CancellationToken);
        Assert.Equal(expectedClosure.DecisionId, retainedClosure.DecisionId);
        Assert.Equal(expectedClosure.VerificationRationale,
            retainedClosure.VerificationRationale);
        Assert.Equal(expectedClosure.ResolutionEvidence.ToArray(),
            retainedClosure.ResolutionEvidence.ToArray());
        Assert.Equal(expectedClosure.Rationale, retainedClosure.Rationale);
        Assert.Equal(expectedClosure.CloserMemberId, retainedClosure.CloserMemberId);
        Assert.Equal(expectedClosure.ClosedBy, retainedClosure.ClosedBy);
        Assert.Equal(expectedClosure.ClosedAt, retainedClosure.ClosedAt);
        Assert.Equal(expectedClosure.SeparationOfDutiesWaiverId,
            retainedClosure.SeparationOfDutiesWaiverId);
    }

    [Fact]
    public async Task ShouldPreserveRunnerSeparationGivenNativeHttpReadiness()
    {
        // Arrange
        var source = await ReadinessAssessmentHandlerTests.Fixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var assessment = await source.RunAsync();
        await using var provider = await ComposeAsync(source.Provider, source.TenantId, source.ProgramId);

        // Act
        var result = await DecideHttpAsync(provider, source.RunnerUserId,
            new DecideReadiness(Uuid.CreateVersion4(), source.TenantId, source.ProgramId, assessment.AssessmentId,
                assessment.Revision, "do_not_proceed", "I ran the assessment."), RequestErrorKind.Forbidden);
        var retained = await ProgramManagementServices.HydrateAsync(provider, new ProgramReadiness(source.TenantId, source.ProgramId));

        // Assert
        Assert.Contains("ran an assessment", result.Error!.Message, StringComparison.Ordinal);
        Assert.Null(retained.DecisionOf(assessment.AssessmentId));
    }

    [Fact]
    public async Task ShouldPreserveProposerSeparationGivenNativeHttpClosure()
    {
        // Arrange
        var source = await OperationsFixture.CreateAsync();
        await using var sourceProvider = source.Provider;
        var finding = await ProposedAsync(source, source.LeadUserId,
            await FindingTests.RaiseWithCompletedActionAsync(source, source.LeadMemberId));
        await using var provider = await ComposeAsync(source.Provider, source.TenantId, source.ProgramId);

        // Act
        var result = await CloseHttpAsync(provider, source.LeadUserId, source.ReviewOf(finding), RequestErrorKind.Forbidden);
        var retained = await ProgramManagementServices.HydrateAsync(provider,
            new FindingAggregate(source.TenantId, source.ProgramId, finding.FindingId));

        // Assert
        Assert.Contains("A proposal author needs a waiver", result.Error!.Message, StringComparison.Ordinal);
        Assert.Null(retained.Closed);
        Assert.Null(retained.PendingClosure);
    }

    static async Task<FindingView> ProposedAsync(OperationsFixture source, Uuid proposer, FindingView finding)
    {
        await source.ReportCorrectiveActionOutcomesAsync(finding.FindingId);
        var proposed = await source.ProposeClosureAsync(proposer, await source.GetFindingAsync(finding.FindingId));
        Assert.True(proposed.IsSuccess, proposed.Error?.Message);
        return proposed.Value;
    }

    internal static async Task<Result<OperationAcceptedResponse>> CloseHttpAsync<TRequest>(IServiceProvider provider,
        Uuid actor, TRequest request, RequestErrorKind? expectedFailure = null)
        where TRequest : IRequest<OperationAcceptedResponse>
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            Context(actor, "http"), CancellationToken.None);
        if (expectedFailure is { } error)
            Assert.Equal(error, result.Error?.Kind);
        else
            Assert.True(result.IsSuccess, result.Error?.Message);
        return result;
    }

    internal static async Task<Result<ReadinessDecisionView>> DecideHttpAsync(IServiceProvider provider, Uuid actor,
        DecideReadiness request, RequestErrorKind? expectedFailure = null)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(request,
            Context(actor, "http"), CancellationToken.None);
        if (expectedFailure is { } error)
        {
            Assert.Equal(error, result.Error?.Kind);
            return Result<ReadinessDecisionView>.Failure(result.Error!);
        }
        Assert.True(result.IsSuccess, result.Error?.Message);
        var process = await ReadinessProcesses.RunDecisionAsync(provider, request.TenantId, request.ProgramId,
            request.CommandId);
        Assert.Equal(ProcessState.Completed, process.State);
        var readiness = scope.ServiceProvider.GetRequiredService<ReadinessReader>();
        var program = await readiness.ReadProgramAsync(request.TenantId, request.ProgramId);
        var view = await readiness.ReadDecisionAsync(request.TenantId, program, request.AssessmentId);
        return Result<ReadinessDecisionView>.Success(Assert.IsType<ReadinessDecisionView>(view));
    }

    internal static RequestDispatchContext Context(Uuid actor, string transport) => new(
        ProgramManagementServices.Actor(actor), transport == "http"
            ? new HttpInvocation("POST", "/synthetic/personal/decision", "/synthetic/personal/decision", "synthetic")
            : transport == "mcp" ? new McpInvocation("synthetic.personal.decision") : new DirectInvocation());

    internal static async Task<ServiceProvider> ComposeAsync(ServiceProvider source, Uuid tenant, Uuid programId,
        IPermissionAuthorizer? permissions = null)
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance"
        }).Build(), developerAuthentication: true);
        var store = source.GetRequiredService<IEventStore>();
        services.AddSingleton(store);
        services.AddSingleton<IDomainEventReader>((IDomainEventReader)store);
        services.AddScoped<ISourceFactResolver>(provider =>
            new EventStoreSourceFactResolver(provider.GetRequiredService<IDomainEventReader>()));
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton(source.GetRequiredService<IImmutableContentStore>());
        permissions ??= new RecordingPermissionAuthorizer(allowed: true);
        services.AddSingleton(permissions);
        services.AddSingleton<IAccessGrantPermissionAuthorizer>(new PermissionBackedAccessGrantPermissionAuthorizer(permissions));
        services.AddSingleton<ITenantActivity, ActiveTenant>();
        services.AddSingleton<ITenantMembershipDirectoryReader, AlwaysMemberDirectory>();
        services.AddScoped<IProgramDirectoryReader, EmptyProgramDirectoryReader>();
        var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await ProgramManagementServices.SeedAsync(provider, new ProgramRules(tenant, programId), program =>
        {
            if (!program.IsCreated)
                Assert.Null(program.Create("Security", new ProgramPlan(null, null, null, null, null, null),
                    Uuid.CreateVersion4(), "Client manager", DateTimeOffset.UtcNow));
            return Result.Success;
        });
        return provider;
    }
}
