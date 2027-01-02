using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Badger.Tests.Testing;

/// <summary>Prepares a production web host to run on in-memory stores without a broker or a database.</summary>
static class InMemoryWebHost
{
    // Portia opens request admission from its startup validator. A host without it answers 503 to every request.
    static readonly string[] RetainedServices = ["ComplianceReadinessLifecycle", "PortiaStartupValidator"];

    /// <summary>Removes the background services and startup dependencies that need live infrastructure.</summary>
    public static void RemoveInfrastructure(IServiceCollection services, params string[] alsoRetained)
    {
        foreach (var descriptor in services.Where(descriptor => descriptor.ServiceType == typeof(IHostedService) &&
                     !RetainedServices.Concat(alsoRetained).Contains(descriptor.ImplementationType?.Name)).ToArray())
            services.Remove(descriptor);

        var portia = (PortiaBuilder)services.Single(static descriptor =>
            descriptor.ServiceType == typeof(PortiaBuilder)).ImplementationInstance!;
        portia.RemoveRequiredDependency("fitz").RemoveRequiredDependency("cassie");
    }
}
