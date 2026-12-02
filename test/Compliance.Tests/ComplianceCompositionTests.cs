using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Bdgrz.Compliance.Features.AuditPackages.Rules;
using Bdgrz.Compliance.Features.Examinations.Contracts;
using Bdgrz.Compliance.Features.Examinations.Services;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Features.Tenants.Processes;
using Bdgrz.Compliance.Tests.Features.AccessControl.Tests;
using Bdgrz.Compliance.Tests.Features.AuditPackages.Tests;
using Bdgrz.Compliance.Tests.Features.Evaluations.Tests;
using Bdgrz.Compliance.Tests.Features.Incidents.Tests;
using Bdgrz.Compliance.Tests.Features.PolicyDistribution.Tests;
using Bdgrz.Compliance.Tests.Features.SystemDescription.Tests;
using Bdgrz.Compliance.Tests.Features.TechnologyInventory.Tests;
using Bdgrz.Compliance.Tests.Features.Tenants.Tests;
using Bdgrz.Compliance;
using Bdgrz.Compliance.Features.Examinations.Readers;
using Bdgrz.Compliance.Features.Incidents.Commands;
using Bdgrz.Compliance.Features.SystemDescription.Aggregates;
namespace Bdgrz.Compliance.Tests;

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
        var result = await bus.AuthorizeAsync(new GetProcessorStatus("TenantRbacBootstrapReactor", null),
            bus.CreateContext(RequestActor.System));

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
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync());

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
            await bus.SendAsync(new UnprotectedCompositionRequest(), RequestActor.Anonymous));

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
        await host.StartAsync();

        // Assert
        await host.StopAsync();
    }

    static HostApplicationBuilder Compose()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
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
