using Badger.Tests.Testing;
using System.Security.Claims;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Workforce.Rules;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Handlers;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Tests;
namespace Badger.Tests.Testing;

/// <summary>
///     The production handler composition for the declared application and system instance operations over
///     in-memory stores. Every call is its own request context with an explicit actor, so tests choose whether a
///     retry comes from the same member or from another one.
/// </summary>
sealed class ApplicationInventoryHost : IAsyncDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);

    readonly ServiceProvider _provider;
    readonly AsyncServiceScope _scope;

    public ApplicationInventoryHost(bool governedRevisions = false)
    {
        var services = new ServiceCollection();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Compliance:Applications:GovernedRevisionsEnabled"] = governedRevisions.ToString(),
        }).Build(), developerAuthentication: true);
        var store = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(store);
        services.AddSingleton<IDomainEventReader>(store);
        services.AddSingleton<IKvClient>(new InMemoryKvClient());
        services.AddSingleton<IAuthoritativeSnapshotReader>(new EventStoreSnapshotReader(store));
        services.AddSingleton<TimeProvider>(new FixedClock());
        services.AddScoped(provider => RestrictedApplicationVisibilityFixture.Create(
            provider.GetRequiredService<IAggregateReader>(), organizationPermission: true));
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _scope = _provider.CreateAsyncScope();
        Tenant = Uuid.CreateVersion4();
        Actor = ActorFor(Uuid.CreateVersion4());
    }

    public Uuid Tenant { get; }

    /// <summary>The member who authors operations unless a test names another one.</summary>
    public ClaimsPrincipal Actor { get; }

    public IServiceProvider Services => _scope.ServiceProvider;

    public IAggregateReader Reader => Services.GetRequiredService<IAggregateReader>();

    public IAggregateWriter Writer => Services.GetRequiredService<IAggregateWriter>();

    public IDomainEventReader Events => Services.GetRequiredService<IDomainEventReader>();

    public DeclareApplicationHandler Declare => Create<DeclareApplicationHandler>();

    public ReviseApplicationHandler Revise => Create<ReviseApplicationHandler>();

    public RetireApplicationHandler Retire => Create<RetireApplicationHandler>();

    public DeclareSystemInstanceHandler DeclareInstance => Create<DeclareSystemInstanceHandler>();

    public ReviseSystemInstanceHandler ReviseInstance => Create<ReviseSystemInstanceHandler>();

    public RetireSystemInstanceHandler RetireInstance => Create<RetireSystemInstanceHandler>();

    public static ClaimsPrincipal ActorFor(Uuid userId, string display = "Inventory manager") => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()), new Claim("name", display)],
        "BdgrzSession"));

    public THandler Create<THandler>() where THandler : class =>
        ActivatorUtilities.CreateInstance<THandler>(Services);

    public InventoryRequestContext<T> Context<T>(T request, ClaimsPrincipal? actor = null) where T : notnull =>
        new(request, actor ?? Actor);

    public Task<T> HydrateAsync<T>(T aggregate) where T : Aggregate => Reader.HydrateAsync(aggregate).AsTask();

    public Task<DeclaredApplication> ApplicationAsync(Uuid applicationId) =>
        HydrateAsync(new DeclaredApplication(Tenant, applicationId));

    public Task<DeclaredSystemInstance> InstanceAsync(Uuid instanceId) =>
        HydrateAsync(new DeclaredSystemInstance(Tenant, instanceId));

    public Task<List<DomainEventRecord>> ApplicationEventsAsync(Uuid applicationId) =>
        StreamAsync(DeclaredApplication.Area, applicationId);

    public Task<List<DomainEventRecord>> InstanceEventsAsync(Uuid instanceId) =>
        StreamAsync(DeclaredSystemInstance.Area, instanceId);

    public async Task<Uuid> RecordPersonAsync(string displayName)
    {
        var personId = Uuid.CreateVersion4();
        var person = new PersonRules(Tenant, personId);
        Assert.True(person.Record(displayName, null, ActorReference.ForMember(Uuid.CreateVersion4(), "Manager"), Now)
            .IsSuccess);
        await PersonSeeds.AppendAsync(_scope.ServiceProvider, person);
        return personId;
    }

    /// <summary>Declares an application through the handler and returns its identity.</summary>
    public async Task<Uuid> DeclareApplicationAsync(Uuid? applicationId = null, ClaimsPrincipal? actor = null,
        string name = "Payroll", string? classification = null, Uuid? owner = null)
    {
        var id = applicationId ?? Uuid.CreateVersion4();
        var result = await Declare.HandleAsync(Context(new DeclareApplication(id, Tenant, name, "Run payroll",
            "Finance", classification, owner, owner), actor), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return id;
    }

    async Task<List<DomainEventRecord>> StreamAsync(string area, Uuid resource)
    {
        var records = new List<DomainEventRecord>();
        try
        {
            await foreach (var record in Events.ReadAsync(new EventStreamAddress(Tenant.ToString(), area,
                               resource.ToString()), 0, CancellationToken.None))
                records.Add(record);
        }
        catch (InvalidOperationException)
        {
            // The in-memory store reports an unwritten stream this way.
        }

        return records;
    }

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
