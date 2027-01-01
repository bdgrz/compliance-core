using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Testing;

/// <summary>
///     Runs a cleanup reactor against a real event store and the real request bus, so a test seeds native facts,
///     lets the reactor discover its work from them and reads the owners back. No directory exists anywhere in the
///     host, which is how a lagging or empty projection is exercised.
/// </summary>
static class CleanupReactorHost
{
    /// <summary>Drives the reactor from its checkpoint until it has consumed every record, as a worker would.</summary>
    public static async Task RunAsync<TReactor>(ServiceProvider provider, Uuid tenantId,
        EventStreamPattern pattern,
        Func<IRequestBus, IDomainEventReader, IAggregateReader, TReactor> create)
        where TReactor : class, IReactor
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var checkpoints = services.GetRequiredService<IProjectionCheckpointStore>();
        await using var fixture = new ApplicationFixture(builder =>
        {
            builder.Services.AddSingleton<IProjectionCheckpointStore>(checkpoints);
            builder.Services.AddSingleton<IDomainEventReader>(services.GetRequiredService<IDomainEventReader>());
            builder.Services.AddSingleton<IEventStore>(services.GetRequiredService<IEventStore>());
            builder.Services.AddSingleton<IRequestBus>(services.GetRequiredService<IRequestBus>());
            builder.Services.AddSingleton<IAggregateReader>(services.GetRequiredService<IAggregateReader>());
            builder.AddReactor<TReactor>(typeof(TReactor).Name, pattern);
            builder.Services.AddScoped<TReactor>(_ => create(services.GetRequiredService<IRequestBus>(),
                services.GetRequiredService<IDomainEventReader>(),
                services.GetRequiredService<IAggregateReader>()));
        });
        await fixture.RunProcessorUntilIdleAsync<TReactor>(new TenantId(tenantId.ToString()));
    }

    /// <summary>Executes an owner operation as the system, as a seeding step.</summary>
    public static async Task SeedAsync<TAggregate>(IServiceProvider provider, TAggregate owner,
        Func<TAggregate, Result> operation) where TAggregate : Aggregate
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(owner,
            item => AggregateOutcome.CommitOnSuccess(operation(item)),
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    /// <summary>Hydrates an owner from the store.</summary>
    public static async Task<TAggregate> ReadAsync<TAggregate>(IServiceProvider provider, TAggregate owner)
        where TAggregate : Aggregate
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(owner);
    }
}
