using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Operations.Processes;

/// <summary>
///     The unordered control occurrence fan-out. The root is a Type II period's
///     <see cref="DueControlOccurrencesGenerated" /> selection; its targets are the canonical occurrence ids of the
///     selection's complete manifest, one <see cref="MaterializeControlOccurrence" /> receiver per target in canonical
///     key order. No receiver depends on another, and the canonical occurrence identity makes a crash, a replay or a
///     second generator that selects the same window converge on one occurrence.
/// </summary>
static class ControlOccurrenceFanOut
{
    public const string ProcessName = "ControlOccurrenceFanOut";
    public const string Materialize = "materialize";

    /// <summary>The only source generation of a selection; a selection is never retried under another generation.</summary>
    public const long Generation = 1;

    public static ProcessDefinition Definition() => new(ProcessName, [nameof(DueControlOccurrencesGenerated)], false,
        [
            new ProcessStageDefinition(Materialize, [nameof(MaterializeControlOccurrence)],
                "One receiver per selected window; canonical OccurrenceId dedupes generators."),
        ], [], Receiver);

    /// <summary>The command id the process driver derives for the receiver of one target of the selection.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string target, string episode) =>
        Badger.Features.Kernel.Services.EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{nameof(MaterializeControlOccurrence)}",
            target, episode);

    static async ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        // A selection that is empty has no targets: the single untargeted step dispatches nothing.
        if (step.Target is null)
            return null;
        var record = step.Record;
        var realm = record.Key.Realm;
        var tenant = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        var occurrenceId = Uuid.Parse(step.Target, CultureInfo.InvariantCulture);
        var store = services.GetRequiredService<IImmutableContentStore>();
        var manifest = await store.ReadJsonAsync<ControlOccurrenceSelectionManifest>(realm, record.Intent, ct)
            .ConfigureAwait(false);
        if (manifest.Selections is null)
            throw new ImmutableContentIntegrityException("The selected occurrence manifest is incomplete.");
        ControlOccurrenceSelection? selection = null;
        foreach (var candidate in manifest.Selections.Where(candidate => candidate.OccurrenceId == occurrenceId))
        {
            if (selection is not null)
                throw new ImmutableContentIntegrityException("The process target has more than one frozen selection.");
            selection = candidate;
        }
        if (selection is null)
            throw new ImmutableContentIntegrityException("The process target is outside its exact frozen selection.");
        var intent = await store.ReadJsonAsync<ControlOccurrenceCreationIntent>(realm, selection.Intent, ct)
            .ConfigureAwait(false);

        var target = new ControlOccurrence(tenant, intent.ProgramId, intent.ControlId, intent.OccurrenceId).Stream;
        return new MaterializeControlOccurrence(step.CommandId, record.Source, target, record.Key.RootOperationId,
            Generation, null, selection.Intent, intent.ProgramId, intent.ControlId, intent.Window,
            intent.OccurrenceId);
    }
}
