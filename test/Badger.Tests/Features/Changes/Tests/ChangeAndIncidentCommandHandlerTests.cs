using System.Security.Claims;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Changes.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.AdvisorCollaboration.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.Boundaries.Tests;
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
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Changes.Commands;
using Badger.Features.Changes.Handlers;
using Badger.Features.Changes.Models;
using Badger.Features.Changes.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Tests.Features.Changes.Tests;

public sealed class ChangeAndIncidentCommandHandlerTests
{
    static readonly DateTimeOffset Now = new(2026, 10, 17, 15, 0, 0, TimeSpan.Zero);
    static readonly Uuid TenantId = Uuid.CreateVersion4();
    static readonly Uuid ProgramId = Uuid.CreateVersion4();
    static readonly Uuid SystemId = Uuid.CreateVersion4();
    static readonly Uuid SystemVersionId = Uuid.CreateVersion4();
    static readonly Uuid EvidenceId = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldRecordReviseAndAssessSignificantChangeGivenCompleteDomainContent()
    {
        // Arrange
        await using var scenario = new Scenario();
        var author = Uuid.CreateVersion4();
        var reviewer = Uuid.CreateVersion4();
        var changeId = Uuid.CreateVersion4();
        var content = new SignificantChangeContent("change_control", "CHG-104", null,
            "Production identity update", "Replace the production identity integration.",
            new DateOnly(2026, 10, 18), null, RbacIds.Member(TenantId, author), [SystemId],
            "high", "restricted", [EvidenceId]);
        var revision = content with { Description = "Replace the production identity integration and reapprove its privileged access." };
        var assessment = new SignificantChangeImpactContent("significant",
            "The identity integration changes an in-scope key control.", false, false, true, false,
            ["control"], [new("system_instance", SystemId, SystemVersionId, 4)], [], [], [],
            [EvidenceId], false);

        // Act
        var recorded = await new RecordSignificantChangeHandler(scenario.ChangeOperations).HandleAsync(
            Scenario.Context(new RecordSignificantChange(TenantId, ProgramId, changeId, content), author),
            CancellationToken.None);
        var revised = await new ReviseSignificantChangeHandler(scenario.ChangeOperations).HandleAsync(
            Scenario.Context(new ReviseSignificantChange(Uuid.CreateVersion4(), TenantId, ProgramId, changeId, 1, revision,
                "Clarified the privileged access impact."), author), CancellationToken.None);
        var assessed = await new AssessSignificantChangeHandler(scenario.ChangeOperations,
            new FixedChangeWorkOwnership(Result.Success)).HandleAsync(
            Scenario.Context(new AssessSignificantChange(Uuid.CreateVersion4(), TenantId, ProgramId, changeId, 2, assessment), reviewer),
            CancellationToken.None);
        var staleAssessment = await new AssessSignificantChangeHandler(scenario.ChangeOperations,
            new FixedChangeWorkOwnership(Result.Success)).HandleAsync(
            Scenario.Context(new AssessSignificantChange(Uuid.CreateVersion4(), TenantId, ProgramId, changeId, 1,
                assessment with { Rationale = "A conflicting stale assessment." }), reviewer), CancellationToken.None);
        var aggregate = await scenario.Changes.RulesAsync(TenantId, ProgramId, changeId, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(recorded.IsSuccess, recorded.Error?.Message);
        Assert.True(revised.IsSuccess, revised.Error?.Message);
        Assert.True(assessed.IsSuccess, assessed.Error?.Message);
        Assert.False(staleAssessment.IsSuccess);
        Assert.Equal(RequestErrorKind.Conflict, staleAssessment.Error!.Kind);
        Assert.Equal("assessed", aggregate.Current!.Status);
        Assert.Equal(revision.Description, aggregate.Current.Current!.Content.Description);
        Assert.Equal(2, aggregate.Current.CurrentVersionNumber);
        Assert.Equal(RbacIds.Member(TenantId, reviewer), aggregate.Current.CurrentAssessment!.AssessedByMemberId);
        Assert.Equal("significant", aggregate.Current.CurrentAssessment.Significance);
    }

    [Fact]
    public async Task ShouldRefuseAssessmentGivenFollowUpWorkOutsideProgram()
    {
        // Arrange
        await using var scenario = new Scenario();
        var author = Uuid.CreateVersion4();
        var changeId = Uuid.CreateVersion4();
        Uuid[] work = [Uuid.CreateVersion4(), Uuid.CreateVersion4()];
        Assert.True((await new RecordSignificantChangeHandler(scenario.ChangeOperations).HandleAsync(
            Scenario.Context(new RecordSignificantChange(TenantId, ProgramId, changeId, new SignificantChangeContent(
                "change_control", "CHG-105", null, "Identity update", "Replace the identity integration.",
                new DateOnly(2026, 10, 18), null, RbacIds.Member(TenantId, author), [SystemId], "high", "restricted",
                [])), author), CancellationToken.None)).IsSuccess);
        var unowned = new RequestError(RequestErrorKind.Conflict, "The work is not in this program.", true);
        var ownership = new FixedChangeWorkOwnership(Result.Failure(unowned));
        var request = new AssessSignificantChange(Uuid.CreateVersion4(), TenantId, ProgramId, changeId, 1,
            new SignificantChangeImpactContent("significant", "The integration changes a key control.", false, false, true,
                false, ["control"], [new("system_instance", SystemId, SystemVersionId, 4)], [work[0]], [work[1]], [], [],
                false));

        // Act
        var result = await new AssessSignificantChangeHandler(scenario.ChangeOperations, ownership).HandleAsync(
            Scenario.Context(request, Uuid.CreateVersion4()), CancellationToken.None);
        var saved = await scenario.Changes.RulesAsync(TenantId, ProgramId, changeId, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(unowned, result.Error);
        Assert.Equal(work.Order(), ownership.Asked.Order());
        Assert.Equal(1, saved.Revision);
        Assert.Null(saved.Current!.CurrentAssessment);
    }

    sealed class Scenario : IAsyncDisposable
    {
        readonly ServiceProvider _services;
        readonly AsyncServiceScope _scope;

        public Scenario()
        {
            var services = new ServiceCollection();
            var events = new InMemoryEventStore();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddPortia();
            _services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            _scope = _services.CreateAsyncScope();
            Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
            Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
            Changes = new SignificantChangeReader(Reader, events, Content);
            ChangeOperations = new SignificantChangeOperations(new NativeOperationExecutor(Reader, Executor, Content), Changes, Content, Clock);
        }

        public IImmutableContentStore Content { get; } = ChangeSeeds.Content();
        public SignificantChangeReader Changes { get; }
        public SignificantChangeOperations ChangeOperations { get; }
        public TimeProvider Clock { get; } = new FixedTimeProvider(Now);
        public IAggregateExecutor Executor { get; }
        public IAggregateReader Reader { get; }

        public static RequestContext<TRequest> Context<TRequest>(TRequest request, Uuid userId)
            where TRequest : IRequestBase => new(request, new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()), new Claim("name", "Test user")],
                "UnitTest")));

        public async ValueTask DisposeAsync()
        {
            await _scope.DisposeAsync();
            await _services.DisposeAsync();
        }
    }

    sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
