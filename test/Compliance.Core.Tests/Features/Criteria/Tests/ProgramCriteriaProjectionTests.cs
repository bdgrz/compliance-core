using System.Runtime.CompilerServices;
using System.Security.Claims;
using Bdgrz.Compliance.Features.Content.Contracts;
using Bdgrz.Compliance.Features.Content.Persistence;
using Bdgrz.Compliance.Features.Criteria.Services;
using Bdgrz.Compliance.Features.Evidence.Models;
using Bdgrz.Compliance.Features.MethodologyTemplates.Events;
using Bdgrz.Compliance.Features.Programs.Commands;
using Bdgrz.Compliance.Features.Programs.Events;
using Bdgrz.Compliance.Features.Programs.Handlers;
using Bdgrz.Compliance.Features.Programs.Models;
using Bdgrz.Compliance.Features.Programs.Projections;
using Bdgrz.Compliance.Features.Programs.Projectors;
using Bdgrz.Compliance.Features.Programs.Readers;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.Boundaries.Tests;
using Bdgrz.Compliance.Tests.Features.Examinations.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.Programs.Tests;
using Bdgrz.Compliance.Tests.Features.SourceFacts.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Work.Tests;
using Bdgrz.Compliance.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace Bdgrz.Compliance.Tests.Features.Criteria.Tests;

[Trait("Category", "CassieIntegration")]
public sealed class ProgramCriteriaProjectionTests
{
    [Fact]
    public async Task ShouldReplaySelectedEditionIntoProgramViewAndHistoryGivenSourceEvents()
    {
        // Arrange
        await using var fixture = new StoreFixture();
        var content = new FitzKvImmutableContentStore(new InMemoryKvClient());
        var tenantId = Uuid.CreateVersion4();
        var editionId = CriteriaCatalog.Platform.Edition.EditionId;
        var actor = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("iss", "bdgrz"), new Claim("sub", Uuid.CreateVersion4().ToString())],
            "BdgrzSession"));
        var plan = new ProgramPlan(null, null, null, null, null, null);
        var creation = new RequestContext<CreateProgram>(new CreateProgram(Uuid.CreateVersion4(), tenantId, "SOC 2",
            plan, Uuid.CreateVersion4()), actor);
        Assert.True((await new CreateProgramHandler(ProgramSeeds.Operations(fixture.Repository, fixture.Repository, fixture.Store, content))
            .HandleAsync(creation, CancellationToken.None)).IsSuccess);
        var programId = creation.Request.ProgramId;
        Assert.True((await new SelectProgramCriteriaEditionHandler(ProgramSeeds.Operations(fixture.Repository, fixture.Repository, fixture.Store, content))
            .HandleAsync(new RequestContext<SelectProgramCriteriaEdition>(
                new SelectProgramCriteriaEdition(Uuid.CreateVersion4(), tenantId, programId, 1, editionId), actor),
                CancellationToken.None)).IsSuccess);
        Assert.True((await new ReviseProgramHandler(ProgramSeeds.Operations(fixture.Repository, fixture.Repository, fixture.Store, content))
            .HandleAsync(new RequestContext<ReviseProgram>(new ReviseProgram(Uuid.CreateVersion4(), tenantId, programId,
                2, "SOC 2 revised", plan), actor), CancellationToken.None)).IsSuccess);
        await using var database = await CassieRepositoryTestDatabase.OpenAsync(CassieProgramSchema.Statements, TestContext.Current.CancellationToken);
        using var replay = BuildReplayWorker(fixture.Store, content, database.Database, tenantId);

        // Act
        await replay.StartAsync(TestContext.Current.CancellationToken);
        ProgramView? current = null;
        IReadOnlyList<ProgramRevisionView> history = [];
        try
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
            while (DateTimeOffset.UtcNow < deadline)
            {
                await using var scope = replay.Services.CreateAsyncScope();
                var directory = scope.ServiceProvider.GetRequiredService<IProgramDirectoryReader>();
                current = await directory.GetAsync(tenantId, programId, TestContext.Current.CancellationToken);
                history = (await directory.ListRevisionsAsync(tenantId, programId, 200, null, TestContext.Current.CancellationToken))
                    ?.Items ?? [];
                if (current?.Revision == 3 && history.Count == 3)
                    break;
                await Task.Delay(50);
            }
        }
        finally
        {
            await replay.StopAsync(TestContext.Current.CancellationToken);
        }

        // Assert
        Assert.NotNull(current);
        Assert.Equal(3, current.Revision);
        Assert.Equal("SOC 2 revised", current.Name);
        Assert.Equal(editionId, current.CriteriaEditionId);
        Assert.Collection(history.OrderBy(static revision => revision.Revision),
            revision => Assert.Equal(creation.Request.EditionId, revision.CriteriaEditionId),
            revision => Assert.Equal((2L, editionId),
                (revision.Revision, revision.CriteriaEditionId)),
            revision => Assert.Equal((3L, editionId),
                (revision.Revision, revision.CriteriaEditionId)));
    }

    static IHost BuildReplayWorker(IDomainEventReader reader, IImmutableContentStore content,
        CassieProjectionDatabase database, Uuid tenant)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = "Development",
        });
        builder.Services.AddSingleton(reader);
        builder.Services.AddSingleton(database);
        builder.Services.AddSingleton<IKvClient, InMemoryKvClient>();
        builder.Services.AddSingleton(content);
        builder.Services.AddSingleton<ITenantDirectory>(new StaticTenantDirectory(
            new TenantId(tenant.ToString())));
        builder.Services.AddScoped<CassieProgramDirectory>();
        builder.Services.AddScoped<IProgramDirectoryProjection>(provider =>
            provider.GetRequiredService<CassieProgramDirectory>());
        builder.Services.AddScoped<IProgramDirectoryReader>(provider =>
            provider.GetRequiredService<CassieProgramDirectory>());
        builder.Services.AddPortiaEvent<ProgramCreated>(2, "bdgrz.program.created");
        builder.Services.AddPortiaEvent<ProgramCreationAttemptFenced>(1, "bdgrz.program.creation_attempt.fenced");
        builder.Services.AddPortiaEvent<ProgramRevised>(2, "bdgrz.program.revised");
        builder.Services.AddPortiaEvent<ProgramCriteriaEditionSelected>(2,
            "bdgrz.program.criteria.selected");
        builder.Services.AddPortia()
            .AddCassieProjection<ProgramDirectoryProjector, CassieProgramDirectory>("ProgramDirectory", WorkloadScope.PerTenant,
                options => options.PollInterval = TimeSpan.FromMilliseconds(10))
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
