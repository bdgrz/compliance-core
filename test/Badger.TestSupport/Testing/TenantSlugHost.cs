using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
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
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Handlers;
using Badger.Features.Tenants.Reactors;
namespace Badger.Tests.Testing;

/// <summary>
///     Composes the tenant slug choreography over an in-memory event store: the real slug and tenant handlers on the
///     real request bus and the two real reactors that carry claims to the slug owner and answers back to the tenant.
///     A test seeds the tenant, drives the reactors a record at a time and can rewind a checkpoint to replay a
///     processed source fact, which is how a crash between a reaction and its checkpoint is exercised.
/// </summary>
sealed class TenantSlugHost : IAsyncDisposable
{
    readonly ApplicationFixture _fixture;
    readonly AsyncServiceScope _scope;

    public TenantSlugHost()
    {
        _fixture = new ApplicationFixture(builder =>
        {
            builder.Services.AddSingleton(TimeProvider.System);
            builder.Services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(
                new PersistenceKvClient(new InMemoryKvClient())));
            builder.Services.AddScoped<NativeOperationExecutor>();
            builder
            .AddRequestHandler<RegisterTenantSlugHandler>()
            .AddRequestHandler<SurrenderTenantSlugHandler>()
            .AddRequestHandler<ConfirmTenantSlugHandler>()
            .AddRequestHandler<RejectTenantSlugHandler>()
            .AddRequestHandler<RequestTenantSlugSurrenderHandler>()
            .AddRequestHandler<ConfirmTenantSlugSurrenderHandler>()
            .AddRequestHandler<RejectTenantSlugSurrenderHandler>()
            .AddRequestAuthorizer<TenantLifecycleReactionAuthorizer>()
            .AddReactor<TenantRegistrationReactor>("TenantRegistration", RegistrationPattern)
            .AddReactor<TenantSlugReactor>("TenantSlug", SlugPattern);
        });
        _scope = _fixture.Services.CreateAsyncScope();
        Events = _scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        Checkpoints = _scope.ServiceProvider.GetRequiredService<IProjectionCheckpointStore>();
        Bus = _scope.ServiceProvider.GetRequiredService<IRequestBus>();
        Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
    }

    static readonly EventStreamPattern RegistrationPattern = EventStreamPattern.ForPattern("bdgrz", "tenants");
    static readonly EventStreamPattern SlugPattern = EventStreamPattern.ForPattern("bdgrz", "tenant-slugs");

    public IDomainEventReader Events { get; }
    public IProjectionCheckpointStore Checkpoints { get; }
    public IRequestBus Bus { get; }
    public IAggregateReader Reader { get; }

    /// <summary>Starts claims and answers: reacts to tenant facts.</summary>
    public ReactorWorkload<TenantRegistrationReactor> Registration { get; } =
        new("TenantRegistration", RegistrationPattern);

    /// <summary>Carries slug owner answers back to the tenant.</summary>
    public ReactorWorkload<TenantSlugReactor> Slugs { get; } = new("TenantSlug", SlugPattern);

    public async Task SeedAsync<T>(T owner, Func<T, Result> operation) where T : Aggregate
    {
        var result = await _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>().ExecuteAsync(owner,
            current => AggregateOutcome.CommitOnSuccess(operation(current)),
            new RequestDispatchContext(RequestActor.System));
        Assert.True(result.IsSuccess, result.Error?.Message);
    }

    /// <summary>Consumes every record the reactor has not yet checkpointed.</summary>
    public ValueTask<ProjectionCheckpoint> RunAsync<TReactor>(ReactorWorkload<TReactor> workload)
        where TReactor : class, IReactor => _fixture.RunProcessorUntilIdleAsync<TReactor>();

    /// <summary>Forgets the reactor's progress, so every source fact is delivered again.</summary>
    public Task RewindAsync<TReactor>(ReactorWorkload<TReactor> workload)
        where TReactor : class, IReactor => Checkpoints.SaveAsync(
            new CheckpointIdentity(workload.Name, workload.Pattern), ProjectionCheckpoint.Start).AsTask();

    public Task<ProjectionCheckpoint> CheckpointAsync<TReactor>(ReactorWorkload<TReactor> workload)
        where TReactor : class, IReactor => Checkpoints.LoadAsync(
            new CheckpointIdentity(workload.Name, workload.Pattern)).AsTask();

    public async Task<List<DomainEvent>> FactsAsync(string realm, string area)
    {
        var facts = new List<DomainEvent>();
        await foreach (var record in Events.ReadAsync(EventStreamPattern.ForPattern(realm, area), EventCursor.Start,
                           CancellationToken.None))
            facts.Add(record.Event);
        return facts;
    }

    public ValueTask<Tenant> TenantAsync(Uuid tenantId) => Reader.HydrateAsync(new Tenant(tenantId));

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _fixture.DisposeAsync();
    }
}

sealed record ReactorWorkload<TReactor>(string Name, EventStreamPattern Pattern)
    where TReactor : class, IReactor;
