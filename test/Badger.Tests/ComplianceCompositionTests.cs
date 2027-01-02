using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Examinations.Contracts;
using Badger.Features.Examinations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.Incidents.Tests;
using Badger.Tests.Features.PolicyDistribution.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger;
using Badger.Features.Examinations.Readers;
using Badger.Features.Incidents.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests;

[Collection("Cassie test server")]
[Trait("Category", "CassieIntegration")]
public sealed class ComplianceCompositionTests
{
    [Fact]
    public void ShouldReturnPortiaBuilderGivenSharedApplicationComposition()
    {
        // Arrange
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
                ["Fitz:ApplicationName"] = "compliance",
            })
            .Build();

        // Act
        var application = services.AddCompliance(configuration);

        // Assert
        Assert.NotNull(application);
    }

    [Fact]
    public async Task ShouldDenyProcessorStatusGivenNoOperationalRoleConfigured()
    {
        // Arrange
        var builder = Compose();
        builder.Configuration["PORTIA_SYSTEM_ADMIN_ROLE"] = "";
        await using var provider = builder.Services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();

        // Act
        var result = await bus.AuthorizeAsync(new GetProcessorStatus("TenantRbacBootstrapReactor", null), bus.CreateContext(RequestActor.System), TestContext.Current.CancellationToken);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal(RequestErrorKind.Forbidden, result.Error.Kind);
    }

    [Fact]
    public async Task ShouldComposeEveryTypeIBaselineSourceFamilyGivenSharedApplication()
    {
        // Arrange
        var builder = Compose();
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();

        // Act
        var contributors = scope.ServiceProvider
            .GetServices<ITypeIBaselineSourceContributor>().ToArray();
        var previewReader = scope.ServiceProvider.GetRequiredService<ITypeIBaselinePreviewReader>();

        // Assert
        Assert.Equal(TypeIBaselineSourceFamilies.Required.Count, contributors.Length);
        Assert.Equal(TypeIBaselineSourceFamilies.Required.Order(StringComparer.Ordinal),
            contributors.Select(static contributor => contributor.Family)
                .Order(StringComparer.Ordinal));
        Assert.IsType<PublishedTypeIBaselinePreviewReader>(previewReader);
    }

    [Fact]
    public async Task ShouldRejectUnprotectedRequestGivenSharedApplicationCompositionWhenPortiaValidationStarts()
    {
        // Arrange
        var builder = Compose();
        _ = builder.Services.AddPortia()
            .AddRequestHandler<UnprotectedCompositionRequestHandler>();
        RemoveFitzConnectionHostedService(builder.Services);
        using var host = builder.Build();

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync(TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains(nameof(UnprotectedCompositionRequest), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldRejectUnprotectedRequestGivenSharedApplicationCompositionWhenPortiaDispatches()
    {
        // Arrange
        var builder = Compose();
        _ = builder.Services.AddPortia()
            .AddRequestHandler<UnprotectedCompositionRequestHandler>();
        await using var provider = builder.Services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var bus = scope.ServiceProvider.GetRequiredService<IRequestBus>();

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            await bus.SendAsync(new UnprotectedCompositionRequest(), RequestActor.Anonymous, TestContext.Current.CancellationToken));

        // Assert
        Assert.Contains(nameof(UnprotectedCompositionRequest), failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ShouldStartGivenEveryRegisteredRequestHasAuthorizationWhenPortiaValidationStarts()
    {
        // Arrange
        var builder = Compose();
        RemoveFitzConnectionHostedService(builder.Services);
        using var host = builder.Build();

        // Act
        await host.StartAsync(TestContext.Current.CancellationToken);

        // Assert
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    static HostApplicationBuilder Compose()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
            ["Compliance:EmailDelivery:Mode"] = "mock",
        });
        _ = builder.Services.AddCompliance(builder.Configuration, developerAuthentication: true);
        return builder;
    }

    static void RemoveFitzConnectionHostedService(IServiceCollection services)
    {
        var descriptor = services.Single(candidate =>
            candidate.ServiceType == typeof(IHostedService) && candidate.ImplementationFactory is not null);
        _ = services.Remove(descriptor);
    }
}
