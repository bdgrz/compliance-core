using System.Security.Claims;
using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Commitments.Rules;
using Badger.Features.Commitments.Services;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Independence.Services;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Commitments.Aggregates;
using Badger.Features.Commitments.Readers;
using Badger.Features.Programs.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Authorizers;
namespace Badger.Tests.Testing;

sealed class CommitmentSourceFixture : IAsyncDisposable
{
    readonly ServiceProvider _provider;
    readonly AsyncServiceScope _scope;
    public InMemoryEventStore Events { get; } = new();
    public IImmutableContentStore Content { get; } = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
    public IAggregateReader Reader { get; }
    public IAggregateWriter Writer { get; }
    public IAggregateExecutor Executor { get; }
    public FixtureClock Clock { get; } = new();
    public CommitmentReader Commitments => new(Reader, Events, Content);
    public CommitmentSourceFixture()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(Events);
        services.AddPortia();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _scope = _provider.CreateAsyncScope();
        Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
    }
    public CommitmentOperations Operations(IImmutableContentStore? content = null) => new(Reader,
        new CommitmentReader(Reader, Events, content ?? Content), new NativeOperationExecutor(Reader, Executor, content ?? Content),
        content ?? Content, Clock, new SeparationOfDutiesWaiverProofResolver(Reader, new EventStoreSourceFactResolver(Events)));
    public Task SeedAsync(CommitmentRules rules) => CommitmentSeeds.AppendAsync(Reader, Writer, Content, rules);
    public async Task SeedProgramAsync(Uuid tenant, Uuid program, Uuid user)
    {
        var owner = new ProgramRules(tenant, program);
        Assert.Null(owner.Create("SOC 2", new ProgramPlan(null, null, null, null, null, null),
            RbacIds.Member(tenant, user), "Lead", Clock.Now));
        await ProgramSeeds.WriteAsync(Reader, Writer, Events, Content, owner);
    }
    public async Task<IReadOnlyList<DomainEvent>> FactsAsync(Uuid tenant, Uuid control)
    {
        var facts = new List<DomainEvent>();
        await foreach (var record in Events.ReadAsync(EventStreamPattern.ForPattern(tenant.ToString(),
            CommitmentDraft.Area, control.ToString()), EventCursor.Start, CancellationToken.None))
            facts.Add(record.Event);
        return facts;
    }
    public static Cntryl.Portia.RequestContext<T> Context<T>(T request, Uuid user, bool http = false, string display = "author@example.test") where T : IRequestBase => new(request,
        new RequestDispatchContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"),
            new Claim("sub", user.ToString()), new Claim("email", display)], "UnitTest")),
            http ? new HttpInvocation("PUT", "/synthetic/control", "/synthetic/control", "synthetic") : null));
    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }
    public sealed class FixtureClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
