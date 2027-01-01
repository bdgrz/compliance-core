using System.Runtime.CompilerServices;
using System.Security.Claims;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Criteria.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Events;
using Badger.Features.Programs.Handlers;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Projections;
using Badger.Features.Programs.Projectors;
using Badger.Features.Programs.Readers;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.Boundaries.Tests;
using Badger.Tests.Features.Examinations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.Programs.Tests;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Tests.Features.TechnologyInventory.Tests;
using Badger.Tests.Features.Work.Tests;
using Badger.Tests.Testing;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
namespace Badger.Tests.Features.Criteria.Tests;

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
                await Task.Delay(50, TestContext.Current.CancellationToken);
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
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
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
