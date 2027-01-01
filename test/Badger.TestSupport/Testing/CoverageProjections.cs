using Cntryl.Fitz.Testing;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.ControlMappings.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Testing;

/// <summary>
///     Registers the coverage projections over an in-memory KV store and catches them up from the
///     in-memory event store, as the per-tenant projectors do on a worker host.
/// </summary>
static class CoverageProjections
{
    public static IServiceCollection AddCoverageProjections(this IServiceCollection services)
    {
        var kv = new InMemoryKvClient();
        services.AddSingleton<IDomainEventReader>(provider =>
            (IDomainEventReader)provider.GetRequiredService<IEventStore>());
        services.AddSingleton(provider => new FitzControlMappingDirectoryV1(kv, provider.GetRequiredService<IImmutableContentStore>()));
        services.AddSingleton<IControlMappingDirectoryReader>(provider =>
            provider.GetRequiredService<FitzControlMappingDirectoryV1>());
        services.AddSingleton(provider => new FitzCriterionApplicabilityDirectoryV1(kv, provider.GetRequiredService<IImmutableContentStore>()));
        services.AddSingleton<ICriterionApplicabilityDirectoryReader>(provider =>
            provider.GetRequiredService<FitzCriterionApplicabilityDirectoryV1>());
        services.AddScoped<CriteriaCoverageReadConsistency>();
        return services;
    }

    public static async Task CatchUpAsync(IServiceProvider provider, Uuid tenantId)
    {
        var events = provider.GetRequiredService<IDomainEventReader>();
        var mappings = provider.GetRequiredService<FitzControlMappingDirectoryV1>();
        await CatchUpAsync(events, tenantId, FitzControlMappingDirectoryV1.ProjectorName,
            FitzControlMappingDirectoryV1.SourceArea,
            await mappings.LoadCheckpointAsync(tenantId), mappings.BeginAsync,
            mappings.ApplyAsync);
        var decisions = provider.GetRequiredService<FitzCriterionApplicabilityDirectoryV1>();
        await CatchUpAsync(events, tenantId, FitzCriterionApplicabilityDirectoryV1.ProjectorName,
            FitzCriterionApplicabilityDirectoryV1.SourceArea,
            await decisions.LoadCheckpointAsync(tenantId), decisions.BeginAsync,
            decisions.ApplyAsync);
    }

    static async Task CatchUpAsync(IDomainEventReader events, Uuid tenantId, string projector,
        string area, ProjectionCheckpoint checkpoint,
        Func<ProjectionBatchContext, CancellationToken, ValueTask<IProjectionBatch>> begin,
        Func<DomainEvent, CancellationToken, ValueTask> apply)
    {
        var pattern = EventStreamPattern.ForPattern(tenantId.ToString(), area);
        await using var batch = await begin(new ProjectionBatchContext(
            new CheckpointIdentity(projector, pattern), checkpoint), CancellationToken.None);
        var cursor = checkpoint.Cursor;
        await foreach (var record in events.ReadAsync(pattern, checkpoint.Cursor,
                           CancellationToken.None))
        {
            await apply(record.Event, CancellationToken.None);
            cursor = record.NextCursor;
        }
        await batch.CommitAsync(new ProjectionCheckpoint(cursor), CancellationToken.None);
    }
}
