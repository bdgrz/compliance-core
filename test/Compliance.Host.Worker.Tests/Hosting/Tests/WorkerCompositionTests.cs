using Bdgrz.Compliance.Features.Criteria.Services;
using Bdgrz.Compliance.Features.Processes.Processes;
using Bdgrz.Compliance.Host.Worker;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Bdgrz.Compliance.Tests.Hosting.Tests;

public sealed class WorkerCompositionTests
{
    [Fact]
    public void ShouldRegisterWorkersAndReadinessWithoutHttpOrMcpGivenWorkerHost()
    {
        // Arrange
        var builder = CreateBuilder(Environments.Development);

        // Act
        WorkerProgram.Configure(builder);
        using var provider = builder.Services.BuildServiceProvider();
        var checks = provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;

        // Assert
        Assert.Contains(builder.Services, service => service.ServiceType == typeof(IHostedService) &&
            service.ImplementationType == typeof(PlatformCriteriaSeedWorker));
        Assert.Contains(builder.Services, service => service.ServiceType == typeof(IHostedService) &&
            service.ImplementationType == typeof(ProcessSweep));
        Assert.Contains(builder.Services, service => service.ServiceType == typeof(IHostedService) &&
            service.ImplementationType?.Name == "WorkDigestDispatchBackgroundService");
        Assert.Contains(builder.Services, service => service.ServiceType == typeof(IHostedService) &&
            service.ImplementationType?.Name == "PortiaWorkloadService");
        Assert.Contains(checks, check => check.Name == "startup" && check.Tags.Contains("ready"));
        Assert.DoesNotContain(builder.Services, service => service.ServiceType == typeof(IServer));
        Assert.DoesNotContain(builder.Services, service =>
            service.ServiceType.FullName?.StartsWith("ModelContextProtocol.", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void ShouldRejectDeveloperAuthenticationGivenProductionWorker()
    {
        // Arrange
        var builder = CreateBuilder(Environments.Production);

        // Act
        var act = () => WorkerProgram.Configure(builder);

        // Assert
        Assert.Throws<InvalidOperationException>(act);
    }

    static HostApplicationBuilder CreateBuilder(string environment)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            EnvironmentName = environment,
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["BDGRZ_DEVELOPER_AUTH"] = "true",
            ["Cassie:ConnectionString"] = "Host=127.0.0.1;Port=55432;Database=postgres;Username=root;Password=unused",
            ["Fitz:Endpoint"] = "ws://fitz:4090/ws",
            ["Fitz:ApplicationName"] = "compliance",
        });
        return builder;
    }
}
