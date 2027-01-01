using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Content.Contracts;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Processes;
using Badger.Features.SourceFacts.Contracts;
using Badger.Tests.Features.AccessControl.Tests;
using Badger;
using Badger.Features.Incidents.Commands;
namespace Badger.Tests.Features.Content.Tests;

public sealed class ContentSourceFactRegistrationTests
{
    [Fact]
    public async Task ShouldResolveOneChildMaterializationProcessGivenCompleteApplicationComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused",
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        }).Build());
        await using var provider = services.BuildServiceProvider();

        // Act
        var catalog = provider.GetRequiredService<ProcessCatalog>();

        // Assert
        Assert.Single(catalog.Definitions, definition => definition.Name == "IndependentChildMaterialization");
    }

    [Fact]
    public async Task ShouldRegisterAndResolveStoreAndSourceResolverGivenApplicationComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();

        // Act
        _ = services.AddCompliance(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=1;Database=unused;Username=unused;Password=unused",
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
            }).Build());

        await using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var resolved = scope.ServiceProvider.GetRequiredService<ISourceFactResolver>();

        // Assert
        Assert.NotNull(resolved);
        Assert.Equal(ServiceLifetime.Singleton,
            services.Last(descriptor => descriptor.ServiceType == typeof(IImmutableContentStore)).Lifetime);
        var resolver = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ISourceFactResolver));
        Assert.Equal(ServiceLifetime.Scoped, resolver.Lifetime);
        Assert.NotNull(resolver.ImplementationFactory);
    }

}
