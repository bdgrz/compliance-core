using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Reactors;
using Badger.Features.UserIdentities.Handlers;
namespace Badger.Features.Processes.Processes;

/// <summary>
/// What a root-fact reactor does: verify the committed source is a native fact of a root kind of its process, make the
/// process record exist (idempotently) before the source checkpoint can advance, then drive it. A failure before
/// the record exists is transient so the reactor retries without advancing its checkpoint; a failure after the
/// record exists is left to the record's own due time and the sweep.
/// </summary>
public sealed class ProcessRootReaction(IProcessRecordStore store, ProcessDriver driver, ProcessCatalog catalog,
    TimeProvider clock)
{
    /// <summary>Creates the record for a committed root fact and drives it once.</summary>
    public async Task<ProcessRecord> StartAsync(string processName, IReactorContext context, ImmutableContentRef intent,
        IEnumerable<string> targets, string worker, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(processName);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(intent);
        var definition = catalog.Get(processName);
        var source = context.Source.Event;
        if (source is not INativeOperationFact native)
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Validation,
                "A process can only start from a native operation fact.", false));
        var kind = Badger.Features.SourceFacts.History.EventKind.Of(source);
        if (!definition.RootSourceEvents.Any(root => kind.StartsWith(root, StringComparison.Ordinal))
            && !definition.RootSourceEvents.Contains(source.GetType().Name, StringComparer.Ordinal))
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Validation,
                $"{source.GetType().Name} does not start {processName}.", false));
        var first = NativeFactReference.Of(context.Source.Stream, source);
        var key = ProcessKey.ForRoot(processName, native.Operation.RootOperationId, first);
        ProcessRecord record;
        try
        {
            record = await store.CreateIfAbsentAsync(ProcessRecord.Start(key,
                first, native.Operation.Episode, intent, targets,
                clock.GetUtcNow()), ct).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // No recoverable record exists yet, so the source checkpoint must not advance.
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The process record for {key} could not be created: {exception.Message}", true));
        }

        return await driver.RunAsync(key, worker, context, ct).ConfigureAwait(false);
    }
}
