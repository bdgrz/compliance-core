using System.Runtime.CompilerServices;
using System.Security.Claims;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Handlers;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Projectors;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.Readiness.Events;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AccessReviews.Tests;
using Badger.Tests.Features.Applications.Tests;
using Badger.Tests.Features.AuditorRequests.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.AuditPopulations.Tests;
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
using Badger.Tests.Features.NativeOperations.Tests;
using Badger.Tests.Features.Operations.Tests;
using Badger.Tests.Features.Policies.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Providers.Tests;
using Badger.Tests.Features.Readiness.Tests;
using Badger.Tests.Features.Remediation.Tests;
using Badger.Tests.Features.Retention.Tests;
using Badger.Tests.Features.Risks.Tests;
using Badger.Tests.Features.Snapshots.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Tests.Features.UserIdentities.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Features.Workforce.Tests;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace Badger.Tests.Features.Programs.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class ProgramStageProjectionTests
{
    static readonly Uuid Runner = Uuid.CreateVersion4();
    static readonly Uuid Decider = Uuid.CreateVersion4();

    [Fact]
    public async Task ShouldEnterTypeIOnlyGivenApprovedEntryDecisionAndNotDeferral()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var tenantId = Uuid.CreateVersion4();
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var approvedProgram = await CreateProgramAsync(fixture, content, tenantId);
        var deferredProgram = await CreateProgramAsync(fixture, content, tenantId);
        await DeferAsync(fixture, content, tenantId, deferredProgram);
        var approvedDecision = await ApproveWithExceptionsAsync(fixture, content, tenantId,
            approvedProgram);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieProgramSchema.Statements, TestContext.Current.CancellationToken);
        using var replay = BuildReplayWorker(fixture.Store, content, database.Database, tenantId);

        // Act
        await replay.StartAsync(TestContext.Current.CancellationToken);
        ProgramView? approved = null;
        ProgramView? deferred = null;
        try
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            while (DateTimeOffset.UtcNow < deadline)
            {
                await using var scope = replay.Services.CreateAsyncScope();
                var directory = scope.ServiceProvider.GetRequiredService<IProgramDirectoryReader>();
                approved = await directory.GetAsync(tenantId, approvedProgram, TestContext.Current.CancellationToken);
                deferred = await directory.GetAsync(tenantId, deferredProgram, TestContext.Current.CancellationToken);
                if (approved?.Stage == "type_i" && deferred is not null)
                    break;
                await Task.Delay(50, TestContext.Current.CancellationToken);
            }
        }
        finally
        {
            await replay.StopAsync(TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.NotNull(approved);
        Assert.Equal("type_i", approved.Stage);
        Assert.Equal("type_ii", approved.NextStage);
        Assert.Equal(approvedDecision, approved.StageDecisionId);
        Assert.Equal(1, approved.Revision);
        Assert.NotNull(approved.StageEnteredBy);
        Assert.NotNull(deferred);
        Assert.Equal("readiness", deferred.Stage);
        Assert.Null(deferred.StageDecisionId);
    }

    static async Task<Uuid> CreateProgramAsync(StoreFixture fixture, IImmutableContentStore content, Uuid tenantId)
    {
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())],
            "BdgrzSession"));
        var creation = new RequestContext<CreateProgram>(new CreateProgram(Uuid.CreateVersion4(), tenantId, "SOC 2",
            new ProgramPlan(null, null, null, null, null, null), Uuid.CreateVersion4()), actor);
        Assert.True((await new CreateProgramHandler(ProgramSeeds.Operations(fixture.Repository, fixture.Repository, fixture.Store, content))
            .HandleAsync(creation, CancellationToken.None)).IsSuccess);
        return creation.Request.ProgramId;
    }

    static async Task<ReadinessAssessmentView> RecordAssessmentAsync(StoreFixture fixture,
        IImmutableContentStore content, Uuid tenantId, Uuid programId)
    {
        var assessmentId = Uuid.CreateVersion4();
        var asOf = DateTimeOffset.UtcNow.AddMinutes(-1);
        var evaluation = ReadinessRules.Evaluate(programId, asOf, null, [], [],
            new Dictionary<Uuid, ControlVersionView?>());
        await ReadinessSeed.AdoptAsync(fixture.Repository, fixture.Repository, content, tenantId, programId,
            assessmentId, evaluation, asOf, Runner, DateTimeOffset.UtcNow);
        return (await new ReadinessReader(fixture.Repository, content, fixture.Store).ReadViewAsync(tenantId, programId, assessmentId))!;
    }

    static async Task DeferAsync(StoreFixture fixture, IImmutableContentStore content, Uuid tenantId, Uuid programId)
    {
        var assessment = await RecordAssessmentAsync(fixture, content, tenantId, programId);
        await ReadinessSeed.DecideAsync(fixture.Repository, fixture.Repository, content, tenantId, programId,
            assessment.AssessmentId, ReadinessDecisionKind.TypeIEntry, ProgramReadiness.Defer, "Not yet.", Decider,
            DateTimeOffset.UtcNow);
    }

    static async Task<Uuid> ApproveWithExceptionsAsync(StoreFixture fixture, IImmutableContentStore content,
        Uuid tenantId, Uuid programId)
    {
        var assessment = await RecordAssessmentAsync(fixture, content, tenantId, programId);
        foreach (var gap in assessment.Gaps)
            await ReadinessSeed.PlanAsync(fixture.Repository, fixture.Repository, content, tenantId, programId,
                gap.GapId, Runner, new DateOnly(2027, 3, 31), "Close.", Runner, DateTimeOffset.UtcNow);
        await ReadinessSeed.DecideAsync(fixture.Repository, fixture.Repository, content, tenantId, programId,
            assessment.AssessmentId, ReadinessDecisionKind.Readiness, ProgramReadiness.Proceed, "Owned.", Decider,
            DateTimeOffset.UtcNow);
        var unresolved = assessment.Gaps.Select(gap => new TypeIEntryUnresolvedItemView(gap.GapId, gap.Kind,
            gap.Subject, gap.RuleId, gap.Explanation, Runner, new DateOnly(2027, 3, 31), true))
            .ToArray();
        return await ReadinessSeed.DecideAsync(fixture.Repository, fixture.Repository, content, tenantId, programId,
            assessment.AssessmentId, ReadinessDecisionKind.TypeIEntry, ProgramReadiness.ApproveWithExceptions,
            "Acknowledged.", Decider, DateTimeOffset.UtcNow, unresolved);
    }

    static IHost BuildReplayWorker(IDomainEventReader reader, IImmutableContentStore content,
        CassieProjectionDatabase database, Uuid tenant)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Services.AddSingleton(reader);
        builder.Services.AddSingleton(database);
        builder.Services.AddSingleton(content);
        builder.Services.AddSingleton<IKvClient, InMemoryKvClient>();
        builder.Services.AddSingleton<ITenantDirectory>(new StaticTenantDirectory(
            new TenantId(tenant.ToString())));
        builder.Services.AddScoped<CassieProgramDirectory>();
        builder.Services.AddScoped<IProgramDirectoryProjection>(provider =>
            provider.GetRequiredService<CassieProgramDirectory>());
        builder.Services.AddScoped<IProgramDirectoryReader>(provider =>
            provider.GetRequiredService<CassieProgramDirectory>());
        builder.Services.AddPortia()
            .AddProjector<ProgramDirectoryProjector, IProgramDirectoryProjection>(
                new CheckpointIdentity("ProgramDirectory", EventStreamPattern.ForTenant()))
            .UseSingleProcessWorkloads()
            .AddWorkers();
        return builder.Build();
    }

    sealed class StaticTenantDirectory(TenantId tenant) : ITenantDirectory
    {
        public async IAsyncEnumerable<TenantId> GetActiveTenantsAsync(
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            yield return tenant;
            await Task.CompletedTask;
        }

        public async IAsyncEnumerable<TenantLifecycleChange> WatchAsync(
            [EnumeratorCancellation] CancellationToken ct = default)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            yield break;
        }
    }
}
