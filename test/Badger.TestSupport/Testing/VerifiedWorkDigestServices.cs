using Badger.Execution.Persistence;
using Cntryl.Fitz.Testing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Work.Services;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Readers;
using Badger.Tests;
namespace Badger.Tests.Testing;

static class VerifiedWorkDigestServices
{
    public static void AddVerifiedWorkDigestReader(this IServiceCollection services)
    {
        services.TryAddSingleton<IImmutableContentStore>(_ => new FitzKvImmutableContentStore(
            new PersistenceKvClient(new InMemoryKvClient())));
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton(new WorkDigestDeliverySettings("https://app.example",
            "/tenants/{tenant_id}/{tenant_slug}/programs/{program_id}/work/{work_item_id}",
            10, TimeSpan.FromMinutes(5), TimeSpan.FromDays(6), TimeSpan.FromMinutes(3), TimeSpan.FromMinutes(1)));
        services.TryAddScoped<ISourceFactResolver, EventStoreSourceFactResolver>();
        services.TryAddScoped<NativeOperationExecutor>();
        services.TryAddScoped<WorkDigestRetryOperations>();
        var originalReader = services.Last(descriptor => !descriptor.IsKeyedService &&
            descriptor.ServiceType == typeof(IAggregateReader));
        var readerKey = new object();
        services.Remove(originalReader);
        if (originalReader.ImplementationInstance is { } instance)
            services.Add(ServiceDescriptor.KeyedSingleton(typeof(IAggregateReader), readerKey, instance));
        else if (originalReader.ImplementationFactory is { } factory)
            services.Add(ServiceDescriptor.DescribeKeyed(typeof(IAggregateReader), readerKey,
                (provider, _) => factory(provider), originalReader.Lifetime));
        else
            services.Add(ServiceDescriptor.DescribeKeyed(typeof(IAggregateReader), readerKey,
                originalReader.ImplementationType!, originalReader.Lifetime));
        services.Add(ServiceDescriptor.Describe(typeof(IAggregateReader), provider =>
            new WorkDigestAggregateReader(provider.GetRequiredKeyedService<IAggregateReader>(readerKey),
                provider.GetRequiredService<IDomainEventReader>(), provider.GetRequiredService<ISourceFactResolver>()), originalReader.Lifetime));
    }
}
