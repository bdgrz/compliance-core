using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Tests.Testing;

/// <summary>Drives admitted client independence previews through their process, as the reactor and sweep do.</summary>
static class IndependenceFacts
{
    /// <summary>Creates (if absent) the process record of an admitted evaluation without dispatching its receiver.</summary>
    public static async Task<ProcessRecord> StartPreviewProcessAsync(IServiceProvider provider, Uuid tenantId,
        Uuid evaluationId)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var owner = await services.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ClientServiceIndependence(tenantId, evaluationId, evaluationId));
        var admitted = owner.AdmissionOf(evaluationId) ?? throw new InvalidOperationException("Admit first.");
        var key = ProcessKey.ForRoot(ClientIndependencePreviewEffects.ProcessName, evaluationId,
            NativeFactReference.Of(owner.Stream, admitted));
        return await services.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(ProcessRecord.Start(key,
            NativeFactReference.Of(owner.Stream, admitted), admitted.Operation.Episode, admitted.Intent, [],
            DateTimeOffset.UtcNow));
    }

    /// <summary>Starts (if absent) and drives the preview process of an admitted evaluation to its end.</summary>
    public static async Task<ProcessRecord> RunPreviewProcessAsync(IServiceProvider provider, Uuid tenantId,
        Uuid evaluationId)
    {
        var started = await StartPreviewProcessAsync(provider, tenantId, evaluationId);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().RunAsync(started.Key, "test-worker",
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
    }
}
