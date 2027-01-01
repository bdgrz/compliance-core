using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Rules;
using Badger.Features.Programs.Services;
using Badger.Execution.Persistence;
using Badger.Tests.Features.AccessControl.Tests;
using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Cntryl.Portia.Testing;
using Microsoft.Extensions.DependencyInjection;
namespace Badger.Tests.Testing;

sealed class ProgramNativeFixture : IAsyncDisposable
{
    readonly ServiceProvider _provider;
    readonly AsyncServiceScope _scope;
    public InMemoryEventStore Events { get; }
    public IImmutableContentStore Content { get; } = new FitzKvImmutableContentStore(new PersistenceKvClient(new InMemoryKvClient()));
    public IAggregateReader Reader { get; }
    public IAggregateWriter Writer { get; }
    public IAggregateExecutor Executor { get; }
    public ProgramReader Programs => new(Reader, Events, Content);
    public ProgramOperations Operations { get; }

    public ProgramNativeFixture(InMemoryEventStore? events = null)
    {
        Events = events ?? new InMemoryEventStore();
        var services = new ServiceCollection();
        services.AddSingleton<IEventStore>(Events);
        services.AddSingleton<IDomainEventReader>(Events);
        services.AddPortia();
        services.AddVerifiedProgramReader();
        _provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        _scope = _provider.CreateAsyncScope();
        Reader = _scope.ServiceProvider.GetRequiredService<IAggregateReader>();
        Writer = _scope.ServiceProvider.GetRequiredService<IAggregateWriter>();
        Executor = _scope.ServiceProvider.GetRequiredService<IAggregateExecutor>();
        Operations = ProgramSeeds.Operations(Reader, Writer, Events, Content);
    }

    public Task PublishAsync(ProgramRules rules) => ProgramSeeds.AppendAsync(Reader, Writer, Events, Content, rules);

    public async ValueTask DisposeAsync()
    {
        await _scope.DisposeAsync();
        await _provider.DisposeAsync();
    }
}
