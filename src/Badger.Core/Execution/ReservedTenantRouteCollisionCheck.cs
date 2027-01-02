using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.TechnologyInventory.Readers;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Execution;

/// <summary>
/// Prevents a newly reserved top-level route from shadowing an existing organization link.
/// The event-sourced slug owner includes retired slugs, so a lagging projection cannot hide
/// a collision during startup. Portia connects the event store in its own started phase, so
/// the check runs in that phase too, after the connection is open.
/// </summary>
public sealed class ReservedTenantRouteCollisionCheck(IServiceScopeFactory scopes) : IHostedLifecycleService
{
    public Task StartingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public async Task StartedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await CheckAsync(scope.ServiceProvider.GetRequiredService<IAggregateReader>(),
            TenantSlugs.ReservedRouteSegments, cancellationToken).ConfigureAwait(false);
    }

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    internal static async Task CheckAsync(IAggregateReader reader, IEnumerable<string> routes,
        CancellationToken ct)
    {
        foreach (var route in routes.Order(StringComparer.Ordinal))
        {
            if (!TenantSlugs.TryNormalizeForLookup(route, out var slug))
                continue;
            var reservation = await reader.HydrateAsync(new TenantSlug(slug, allowReserved: true), ct)
                .ConfigureAwait(false);
            if (reservation.OwningTenantId is not null)
                throw new InvalidOperationException(
                    $"The reserved top-level route '{slug}' is already an organization slug.");
        }
    }
}
