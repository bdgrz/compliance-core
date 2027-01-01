using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Readiness.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Tests.Testing;

/// <summary>
///     Starts and drives the readiness processes of a composed provider exactly as their root reactors and the process
///     worker would: the process record is created from the committed root fact, then the driver runs it.
/// </summary>
static class ReadinessProcesses
{
    /// <summary>Starts (if absent) the run process of an admitted run.</summary>
    public static async Task<ProcessRecord> StartRunAsync(IServiceProvider provider, Uuid tenantId, Uuid programId,
        Uuid assessmentId, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var program = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ProgramReadiness(tenantId, programId, assessmentId), ct);
        var requested = program.RequestedRun(assessmentId) ?? throw new InvalidOperationException("Not admitted.");
        return await scope.ServiceProvider.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(
            ProcessRecord.Start(ProcessKey.ForRoot(ReadinessEffects.RunProcessName, assessmentId,
                NativeFactReference.Of(program.Stream, requested)), NativeFactReference.Of(program.Stream, requested),
                requested.Operation.Episode, requested.Intent, [], DateTimeOffset.UtcNow), ct);
    }

    /// <summary>Drives the run process of an admitted run until it is terminal or waits.</summary>
    public static async Task<ProcessRecord> RunRunAsync(IServiceProvider provider, Uuid tenantId, Uuid programId,
        Uuid assessmentId, CancellationToken ct = default)
    {
        var record = await StartRunAsync(provider, tenantId, programId, assessmentId, ct);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().RunAsync(record.Key, "test-worker",
            new RequestDispatchContext(RequestActor.System), ct);
    }

    /// <summary>Starts (if absent) the decision process of an accepted decision.</summary>
    public static async Task<ProcessRecord> StartDecisionAsync(IServiceProvider provider, Uuid tenantId, Uuid programId,
        Uuid commandId, CancellationToken ct = default)
    {
        await using var scope = provider.CreateAsyncScope();
        var program = await scope.ServiceProvider.GetRequiredService<IAggregateReader>()
            .HydrateAsync(new ProgramReadiness(tenantId, programId, commandId), ct);
        var accepted = program.AcceptedDecision(commandId) ?? throw new InvalidOperationException("Not accepted.");
        var terms = ProgramReadiness.DecisionTerms(accepted)!.Value;
        var content = scope.ServiceProvider.GetRequiredService<IImmutableContentStore>();
        var intent = await content.ReadJsonAsync<ReadinessDecisionIntent>(tenantId.ToString(), terms.Intent, ct);
        var targets = await ReadinessDecisionProcess.TargetsAsync(content, tenantId, intent, ct);
        return await scope.ServiceProvider.GetRequiredService<IProcessRecordStore>().CreateIfAbsentAsync(
            ProcessRecord.Start(ProcessKey.ForRoot(ReadinessEffects.DecisionProcessName, commandId,
                NativeFactReference.Of(program.Stream, accepted)), NativeFactReference.Of(program.Stream, accepted),
                ((INativeOperationFact)accepted).Operation.Episode, terms.Intent, targets, DateTimeOffset.UtcNow), ct);
    }

    /// <summary>Drives the decision process of an accepted decision until it is terminal or waits.</summary>
    public static async Task<ProcessRecord> RunDecisionAsync(IServiceProvider provider, Uuid tenantId, Uuid programId,
        Uuid commandId, CancellationToken ct = default)
    {
        var record = await StartDecisionAsync(provider, tenantId, programId, commandId, ct);
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessDriver>().RunAsync(record.Key, "test-worker",
            new RequestDispatchContext(RequestActor.System), ct);
    }

    /// <summary>The receiver command a step of a record builds, with the deterministic command id of the driver.</summary>
    public static async Task<IRequest<ReceiverOutcome>?> StepAsync(IServiceProvider provider, string processName,
        ProcessRecord record, string stage, string receiver, string? target)
    {
        await using var scope = provider.CreateAsyncScope();
        var definition = scope.ServiceProvider.GetRequiredService<ProcessCatalog>().Get(processName);
        return await definition.CreateReceiver(new ProcessStep(record, stage, receiver, target,
            Badger.Features.Kernel.Services.EffectIdentity.CommandId(record.Source.EventId, $"{processName}:{receiver}",
                target ?? "-", record.Episode)), scope.ServiceProvider, CancellationToken.None);
    }

    /// <summary>Dispatches a receiver as the trusted process principal, in its own scope.</summary>
    public static async Task<Result<ReceiverOutcome>> SendReceiverAsync(IServiceProvider provider,
        IRequest<ReceiverOutcome> command)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IRequestBus>().DispatchAsync(command,
            new RequestDispatchContext(RequestActor.System), CancellationToken.None);
    }
}
