using Cntryl.Portia;
using Cntryl.Portia.Testing;

namespace Badger.Tests.Testing;

/// <summary>Exposes a composed Portia fixture as a service provider and its public processor drain APIs.</summary>
public sealed class PortiaApplicationProvider(Action<PortiaBuilder> configure) : IServiceProvider, IAsyncDisposable
{
    readonly ApplicationFixture _fixture = new(builder =>
    {
        TestHostEnvironment.AddTo(builder.Services);
        configure(builder);
    });

    public IServiceProvider Services => _fixture.Services;

    public object? GetService(Type serviceType) => Services.GetService(serviceType);

    public ValueTask<ProjectionCheckpoint> RunProcessorUntilIdleAsync<TProcessor>(TenantId? tenant = null,
        CancellationToken ct = default) where TProcessor : class =>
        _fixture.RunProcessorUntilIdleAsync<TProcessor>(tenant, ct);

    public ValueTask RunUntilIdleAsync(TenantId tenant, CancellationToken ct = default) =>
        _fixture.RunUntilIdleAsync([tenant], ct);

    public ValueTask DisposeAsync() => _fixture.DisposeAsync();
}
