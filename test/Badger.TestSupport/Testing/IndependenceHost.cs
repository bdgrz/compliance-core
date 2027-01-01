using System.Security.Claims;
using Cntryl.Fitz;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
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
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Commands;
using Badger.Features.Providers.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Readers;
namespace Badger.Tests.Testing;

/// <summary>
///     The production composition over in-memory stores with a current client administrator: every command runs
///     through the real bus, authorizers, handlers, content store and process driver.
/// </summary>
sealed class IndependenceHost : IAsyncDisposable
{
    public static readonly DateTimeOffset At = new(2026, 10, 7, 12, 0, 0, TimeSpan.Zero);

    readonly ApplicationFixture _fixture;

    public IndependenceHost(bool permitted = true,
        Func<IImmutableContentStore, IImmutableContentStore>? configureContent = null, TimeProvider? clock = null)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused",
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        };
        ProfessionalDutyAssertionTestIssuer.AddConfiguration(settings);
        var events = new InMemoryEventStore();
        _fixture = new ApplicationFixture(builder =>
        {
            var services = builder.Services;
            services.AddLogging();
            services.AddSingleton<IHostEnvironment>(new TestHostEnvironment());
            services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(settings).Build(),
                developerAuthentication: true);
            if (clock is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock);
            }
            services.RemoveAll<IProjectionCheckpointStore>();
            services.AddSingleton<IProjectionCheckpointStore, InMemoryProjectionCheckpointStore>();
            services.AddSingleton<IEventStore>(events);
            services.AddSingleton<IDomainEventReader>(events);
            services.AddSingleton<ISourceFactResolver, EventStoreSourceFactResolver>();
            services.AddSingleton<IKvClient>(new InMemoryKvClient());
            if (configureContent is not null)
                services.AddSingleton<IImmutableContentStore>(provider => configureContent(
                    new FitzKvImmutableContentStore(provider.GetRequiredService<IKvClient>())));
            services.AddSingleton<IPermissionAuthorizer>(new RecordingPermissionAuthorizer(permitted));
            services.AddSingleton<IPlatformUserDirectoryReader>(new AnyPlatformUserDirectory());
            services.AddSingleton<ITenantActivity>(new ActiveTenant());
            services.AddSingleton<ITenantMembershipDirectoryReader>(new FixedMembershipDirectory(true));
        });
        Provider = _fixture.Services;
        Scope = Provider.CreateAsyncScope();
    }

    public Uuid Tenant { get; } = Uuid.CreateVersion4();

    public Uuid User { get; } = Uuid.CreateVersion4();

    public ApplicationFixture Fixture => _fixture;

    public IServiceProvider Provider { get; }

    public AsyncServiceScope Scope { get; }

    public ClaimsPrincipal Actor => ActorFor(User);

    public IRequestBus Bus => Scope.ServiceProvider.GetRequiredService<IRequestBus>();

    public IImmutableContentStore Content => Scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();

    public ActorReference MemberReference => ActorReference.ForMember(RbacIds.Member(Tenant, User),
        "Synthetic client administrator");

    /// <summary>The wire form of a value, for comparing views whose collections compare by reference.</summary>
    public static string Json<T>(T value) => System.Text.Json.JsonSerializer.Serialize(value,
        ComplianceCoreJsonMetadata.Default.GetTypeInfo(typeof(T))!);

    public static ClaimsPrincipal ActorFor(Uuid user) => new(new ClaimsIdentity([
        new Claim("iss", "bdgrz"), new Claim("sub", user.ToString())], "BdgrzSession"));

    public ValueTask<Result<TResult>> SendAsync<TResult>(IRequest<TResult> request, ClaimsPrincipal? actor = null) =>
        Bus.SendAsync(request, actor ?? Actor);

    /// <summary>Dispatches a request as a personal HTTP call by <paramref name="actor" /> (default: the client administrator).</summary>
    public ValueTask<Result<TResult>> HttpAsync<TResult>(IRequest<TResult> request, ClaimsPrincipal? actor = null) =>
        Bus.DispatchAsync(request, new RequestDispatchContext(actor ?? Actor,
            new HttpInvocation("PUT", "/synthetic/decision", "/synthetic/decision", "synthetic")),
            CancellationToken.None);

    public async Task<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate) where TAggregate : Aggregate =>
        await Scope.ServiceProvider.GetRequiredService<IAggregateReader>().HydrateAsync(aggregate);

    /// <summary>Registers an active staff member of a practice in the firm directory.</summary>
    public Task<FirmStaffMemberView> RegisterStaffAsync(string practice = "advisory") =>
        FirmStaffFacts.RegisterAsync(Provider, Uuid.CreateVersion4(), Uuid.CreateVersion4(), practice,
            "Synthetic staff source", ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Synthetic operator"),
            At);

    /// <summary>Retains the first draft rule version, as the platform operator would author it.</summary>
    public Task SeedDraftRulesAsync(IndependenceRuleContent? content = null) =>
        ProgramManagementServices.SeedAsync(Provider, new IndependenceRuleCatalogRules(), catalog => catalog.ReviseRules(
            Uuid.CreateVersion4(), catalog.Sequence, content ?? DefaultRules,
            ActorReference.ForPlatformOperator(Uuid.CreateVersion4(), "Synthetic operator"), At));

    public static IndependenceRuleContent DefaultRules { get; } = new(12,
        [new IndependenceServiceRuleContent("design", "impairing", "impairing"),
         new IndependenceServiceRuleContent("readiness", "conditionally_compatible", "impairing")],
        "Synthetic draft source");

    public static NonattestServiceContent Service(string kind = "design", DateOnly? start = null, DateOnly? end = null,
        params Uuid[] staff) => new(Uuid.CreateVersion4(), kind, start ?? new DateOnly(2026, 1, 1), end,
        staff.Length == 0 ? [Uuid.CreateVersion4()] : staff, false, "Synthetic client source");

    public static ServiceEngagementDraftContent Draft(FirmStaffMemberView lead, string scope = "Synthetic scope") =>
        new(lead.Practice, scope, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), lead.StaffMemberId);

    /// <summary>A draft with no end of period, so the effective date of a later assignment never expires.</summary>
    public static ServiceEngagementDraftContent OpenDraft(FirmStaffMemberView lead, string scope = "Synthetic scope") =>
        new(lead.Practice, scope, new DateOnly(2026, 1, 1), null, lead.StaffMemberId);

    public async Task<List<TEvent>> EventsAsync<TEvent>(EventStreamAddress stream) where TEvent : DomainEvent
    {
        var found = new List<TEvent>();
        try
        {
            await foreach (var record in Scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                               .ReadAsync(stream, 0))
                if (record.Event is TEvent typed)
                    found.Add(typed);
        }
        catch (InvalidOperationException)
        {
            // The in-memory store reports an unwritten stream this way.
        }

        return found;
    }

    public Task<ProcessRecord> RunPreviewAsync(Uuid evaluationId) =>
        IndependenceFacts.RunPreviewProcessAsync(Provider, Tenant, evaluationId);

    public async ValueTask DisposeAsync()
    {
        await Scope.DisposeAsync();
        await _fixture.DisposeAsync();
    }

    sealed class TestHostEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "Badger.Tests";

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();

        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;

        public string EnvironmentName { get; set; } = Environments.Development;
    }
}
