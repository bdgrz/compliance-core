using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.Kernel.Services;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Processes;
namespace Badger.Tests.Features.Risks.Tests;

/// <summary>Drives a requested risk decision from its committed root through the production process definition.</summary>
static class RiskDecisionProcesses
{
    public static async Task<ProcessRecord> RunAsync(IServiceProvider provider, Uuid tenantId, Uuid riskId,
        Uuid decisionId, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var record = await PrepareAsync(scope.ServiceProvider, tenantId, riskId, decisionId, ct);
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().RunAsync(record.Key, "test-worker",
            new RequestDispatchContext(RequestActor.System), ct);
    }

    /// <summary>Sends one receiver the driver would send, with its own command identity, and stops there.</summary>
    public static async Task<Result<ReceiverOutcome>> SendAsync(IServiceProvider provider, Uuid tenantId, Uuid riskId,
        Uuid decisionId, string stage, string receiver, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var record = await PrepareAsync(services, tenantId, riskId, decisionId, ct);
        var step = new ProcessStep(record, stage, receiver, null, EffectIdentity.CommandId(record.Source.EventId,
            $"{record.Key.ProcessKind}:{receiver}", "-", record.Episode));
        var command = await services.GetRequiredService<ProcessCatalog>().Get(record.Key.ProcessKind)
            .CreateReceiver(step, services, ct)
            ?? throw new InvalidOperationException($"{receiver} is not selected.");
        return await services.GetRequiredService<IRequestBus>().SendAsync(command,
            new RequestDispatchContext(RequestActor.System), ct);
    }

    static async Task<ProcessRecord> PrepareAsync(IServiceProvider services, Uuid tenantId, Uuid riskId, Uuid decisionId,
        CancellationToken ct)
    {
        var stream = new RiskEvaluation(tenantId, riskId).Stream;
        RiskDecisionRequested? requested = null;
        await foreach (var record in services.GetRequiredService<IDomainEventReader>().ReadAsync(stream, 0, ct))
            if (record.Event is RiskDecisionRequested fact && fact.Operation.LogicalId == decisionId)
                requested = fact;
        if (requested is null)
            throw new InvalidOperationException("The risk decision was not requested.");
        var source = NativeFactReference.Of(stream, requested);
        return await services.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(ProcessRecord.Start(
            ProcessKey.ForRoot(RiskDecisionEffects.ProcessName, decisionId, source), source,
            requested.Operation.Episode, requested.Intent, [], DateTimeOffset.UtcNow), ct);
    }
}
