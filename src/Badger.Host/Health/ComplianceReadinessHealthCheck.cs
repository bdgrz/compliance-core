using Microsoft.Extensions.Diagnostics.HealthChecks;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
namespace Badger.Host.Health;

sealed class ComplianceReadinessHealthCheck(ComplianceReadiness readiness) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(
            readiness.IsReady
                ? HealthCheckResult.Healthy("Application startup completed.")
                : HealthCheckResult.Unhealthy("Application startup is incomplete."));
}
