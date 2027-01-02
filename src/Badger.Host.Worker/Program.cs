using Badger.Features.Criteria.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Work.Services;
using Badger.Host;
using Badger.Host.Health;
using Cntryl.Portia;

namespace Badger.Host.Worker;

/// <summary>Runs projection, reactor and background-processing workloads.</summary>
public static class WorkerProgram
{
    public static async Task Main(string[] args)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateApplicationBuilder(args);
        Configure(builder);

        await builder.Build().RunAsync();
    }

    internal static void Configure(HostApplicationBuilder builder)
    {
        builder.Configuration.AddComplianceEnvironmentAliases();
        var developerAuthentication = builder.Configuration.GetValue("BDGRZ_DEVELOPER_AUTH", false) ||
            string.Equals(builder.Configuration["Compliance:Authentication:Mode"], "Development",
                StringComparison.OrdinalIgnoreCase);
        if (developerAuthentication && !builder.Environment.IsDevelopment())
            throw new InvalidOperationException(
                "BDGRZ_DEVELOPER_AUTH is only available in the Development environment.");

        builder.Services
            .AddCompliance(builder.Configuration, developerAuthentication,
                requireRealEmailDelivery: !builder.Environment.IsDevelopment())
            .AddWorkers();
        builder.Services.AddHostedService<PlatformCriteriaSeedWorker>();
        builder.Services.AddHostedService<WorkDigestDispatchBackgroundService>();
        builder.Services.AddHostedService<WorkEscalationWorker>();
        builder.Services.AddHostedService<ProcessSweep>();
        builder.Services.AddComplianceHealthChecks();
        builder.Services.AddTenantPathLogRedaction();
    }
}
