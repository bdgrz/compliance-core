using System.Security.Claims;
using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Readers;
using Badger.Features.SourceUse.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

sealed class IndependenceCatalogSourceFixture : IAsyncDisposable
{
    readonly ServiceProvider _provider;
    readonly AsyncServiceScope _scope;
    public IndependenceCatalogSourceFixture()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(Events);
        services.AddPortia();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateAsyncScope();
        Reader = new SourceUseAggregateReader(_scope.ServiceProvider.GetRequiredService<IAggregateReader>(), Events);
        Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        Executor = new AggregateExecutor(Reader, Writer);
    }
    public InMemoryEventStore Events { get; } = new();
    public IImmutableContentStore Content { get; } = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
    public IAggregateReader Reader { get; }
    public IAggregateWriter Writer { get; }
    public IAggregateExecutor Executor { get; }
    public IndependenceRuleCatalogReader Rules => new(Reader, Content);
    public IndependenceRuleRatificationReader Ratifications => new(Reader, Content);
    public IndependenceRuleCatalogOperations Operations(IImmutableContentStore? content = null) => new(
        new NativeOperationExecutor(Reader, Executor, content ?? Content), new(Reader, content ?? Content), content ?? Content, TimeProvider.System);
    public Task SeedAsync(IndependenceRuleCatalogRules rules) => IndependenceCatalogSeeds.AppendAsync(Reader, Writer, Content, rules);
    public Task SeedAsync(IndependenceRuleRatificationRules rules) => IndependenceCatalogSeeds.AppendAsync(Reader, Writer, Content, rules);
    public static Cntryl.Portia.RequestContext<T> Context<T>(T request, Uuid user, string display = "Operator") where T : IRequestBase => new(request,
        new RequestDispatchContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim("iss", "bdgrz"), new Claim("sub", user.ToString()),
            new Claim("name", display)], "UnitTest")), new HttpInvocation("PUT", "/rules", "/rules", "native-catalog-test")));
    public async Task<IReadOnlyList<DomainEvent>> FactsAsync(EventStreamAddress stream)
    {
        var result = new List<DomainEvent>();
        await foreach (var record in Events.ReadAsync(EventStreamPattern.ForPattern(stream.Realm, stream.Area, stream.Resource), EventCursor.Start, CancellationToken.None))
            if (!record.Event.Metadata.IsAudit)
                result.Add(record.Event);
        return result;
    }
    public async ValueTask DisposeAsync() { await _scope.DisposeAsync(); await _provider.DisposeAsync(); }
}
