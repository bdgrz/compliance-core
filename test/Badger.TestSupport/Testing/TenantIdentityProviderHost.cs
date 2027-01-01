using System.Security.Claims;
using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Aggregates;
using Badger.Features.UserIdentities.Authorizers;
using Badger.Features.UserIdentities.Commands;
using Badger.Features.UserIdentities.Events;
using Badger.Features.UserIdentities.Handlers;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Tests.Testing;

/// <summary>
///     Composes the five tenant identity-provider handlers over an in-memory event store and content store. A test
///     configures, tests, rotates and disables a connection exactly as the personal HTTP actor and the named test
///     worker would, and reads the stream back to see what facts and content were frozen.
/// </summary>
sealed class TenantIdentityProviderHost : IAsyncDisposable
{
    public const string Reference = "vault://tenant/idp/credential-v1";
    public const string NextReference = "vault://tenant/idp/credential-v2";

    readonly ServiceProvider _provider;
    readonly AsyncServiceScope _scope;

    public TenantIdentityProviderHost(DateTimeOffset? now = null)
    {
        Clock = new MutableClock(now ?? new DateTimeOffset(2026, 10, 17, 20, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        var store = new InMemoryEventStore();
        services.AddSingleton<IEventStore>(store);
        services.AddSingleton<IDomainEventReader>(store);
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IImmutableContentStore>(new FitzKvImmutableContentStore(
            new PersistenceKvClient(new InMemoryKvClient())));
        services.AddScoped<NativeOperationExecutor>();
        services.AddPortia();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _scope = _provider.CreateAsyncScope();
        Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        Events = _scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        Content = _scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var operations = _scope.ServiceProvider.GetRequiredService<NativeOperationExecutor>();
        Configure = new ConfigureTenantIdentityProviderHandler(operations, Content, Clock);
        Test = new TestTenantIdentityProviderHandler(operations, Content, Clock);
        Record = new RecordTenantIdentityProviderTestResultHandler(operations, Content, Clock);
        Rotate = new RotateTenantIdentityProviderCredentialsHandler(operations, Content, Clock);
        Disable = new DisableTenantIdentityProviderHandler(operations, Content, Clock);
    }

    public Uuid TenantId { get; } = Uuid.CreateVersion4();

    public Uuid ProviderId { get; } = Uuid.CreateVersion4();

    public Uuid UserId { get; } = Uuid.CreateVersion4();

    public MutableClock Clock { get; }

    public IAggregateReader Reader { get; }

    public IDomainEventReader Events { get; }

    public IImmutableContentStore Content { get; }

    public ConfigureTenantIdentityProviderHandler Configure { get; }

    public TestTenantIdentityProviderHandler Test { get; }

    public RecordTenantIdentityProviderTestResultHandler Record { get; }

    public RotateTenantIdentityProviderCredentialsHandler Rotate { get; }

    public DisableTenantIdentityProviderHandler Disable { get; }

    public Uuid MemberId => RbacIds.Member(TenantId, UserId);

    public ConfigureTenantIdentityProvider ConfigureCommand(Uuid? commandId = null, string reference = Reference,
        long expectedRevision = 0) => new(commandId ?? Uuid.CreateVersion4(), TenantId, ProviderId,
        "https://idp.example.test", "client-app", reference, ["client-app", "api://compliance"], expectedRevision);

    public RotateTenantIdentityProviderCredentials RotateCommand(long expectedRevision, Uuid? commandId = null,
        string reference = NextReference, string rotationReference = "rotation-2026-10") =>
        new(commandId ?? Uuid.CreateVersion4(), TenantId, ProviderId, reference, rotationReference, expectedRevision);

    public async Task<TenantIdentityProvider> ProviderAsync() =>
        await Reader.HydrateAsync(new TenantIdentityProvider(TenantId, ProviderId));

    public async Task<Result> ConfigureAsync(ConfigureTenantIdentityProvider? command = null) =>
        await Configure.HandleAsync(Context(command ?? ConfigureCommand()), CancellationToken.None);

    /// <summary>Requests a test and returns the persisted request event id.</summary>
    public async Task<Uuid> RequestTestAsync(string testKey, long expectedRevision)
    {
        var result = await Test.HandleAsync(Context(new TestTenantIdentityProvider(TenantId, ProviderId, expectedRevision,
            testKey)), CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
        return await FindTestRequestEventIdAsync(testKey);
    }

    /// <summary>Records a result as the named worker, caused by the exact request.</summary>
    public async Task<Result> RecordResultAsync(Uuid requestEventId, long expectedRevision,
        TenantIdentityProviderTestResultContent result, DateTimeOffset? completedAt = null, Uuid? commandId = null) =>
        await Record.HandleAsync(WorkerContext(new RecordTenantIdentityProviderTestResult(
            commandId ?? RecordTenantIdentityProviderTestResultHandler.CommandIdOf(requestEventId, TenantId, ProviderId),
            TenantId, ProviderId, expectedRevision, requestEventId, result, completedAt ?? Clock.GetUtcNow()),
            requestEventId), CancellationToken.None);

    public async Task<List<DomainEvent>> ReadEventsAsync()
    {
        var events = new List<DomainEvent>();
        try
        {
            await foreach (var record in Events.ReadAsync(new TenantIdentityProvider(TenantId, ProviderId).Stream, 0,
                               CancellationToken.None))
                events.Add(record.Event);
        }
        catch (InvalidOperationException)
        {
            // An unknown stream reads as empty.
        }

        return events;
    }

    public async Task<Uuid> FindTestRequestEventIdAsync(string testKey)
    {
        await foreach (var record in Events.ReadAsync(new TenantIdentityProvider(TenantId, ProviderId).Stream, 0,
                           CancellationToken.None))
        {
            if (record.Event is TenantIdentityProviderTestRequested requested && requested.TestKey == testKey)
                return record.Event.Metadata.EventId;
        }

        throw new InvalidOperationException("The provider test request event was not persisted.");
    }

    public Cntryl.Portia.RequestContext<T> Context<T>(T request, Uuid? userId = null) where T : IRequestBase
    {
        var path = request switch
        {
            ConfigureTenantIdentityProvider => "/api/v1/tenants/test/identity-providers/test/command",
            TestTenantIdentityProvider => "/api/v1/tenants/test/identity-providers/test/tests/key",
            RotateTenantIdentityProviderCredentials =>
                "/api/v1/tenants/test/identity-providers/test/credential-rotations/command",
            _ => "/api/v1/tenants/test/identity-providers/test/disable/command",
        };
        return new(request, new RequestDispatchContext(Actor(userId ?? UserId),
            new HttpInvocation("PUT", path, path, "identity-provider-test")));
    }

    public static Cntryl.Portia.RequestContext<RecordTenantIdentityProviderTestResult> WorkerContext(
        RecordTenantIdentityProviderTestResult request, Uuid causationId, ClaimsPrincipal? actor = null,
        RequestInvocation? invocation = null) => new(request,
        new RequestDispatchContext(actor ?? RequestActor.CreateSystem(
                RecordTenantIdentityProviderTestResultAuthorizer.ProcessId, "bdgrz.system"),
            invocation ?? new DirectInvocation(),
            new RequestMetadata(Uuid.CreateVersion4(), Uuid.CreateVersion4(), causationId)));

    public static TenantIdentityProviderTestResultContent Passed(string testKey) => new(testKey, "passed", null, null);

    public static TenantIdentityProviderTestResultContent Failed(string testKey) =>
        new(testKey, "failed", "invalid_client", "The provider rejected the configured client credentials.");

    static ClaimsPrincipal Actor(Uuid userId) => new(new ClaimsIdentity(
        [new Claim("iss", "bdgrz"), new Claim("sub", userId.ToString()),
            new Claim("email", "administrator@example.test")], "BdgrzSession"));

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    /// <summary>A clock a test moves forward.</summary>
    public sealed class MutableClock(DateTimeOffset now) : TimeProvider
    {
        DateTimeOffset _now = now;

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }
}
