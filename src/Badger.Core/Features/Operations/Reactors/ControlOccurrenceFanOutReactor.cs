using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Operations.Reactors;
/// <summary>
///     Starts <c>ControlOccurrenceFanOut</c> from a committed Type II selection. The process record, with the complete
///     canonical target list of the selection's manifest, exists before the source checkpoint advances; the sweep
///     resumes it if this reactor stops. A manifest that cannot be read yet is transient: no record is created from an
///     unverified selection.
/// </summary>
sealed partial class ControlOccurrenceFanOutReactor(ProcessRootReaction process, IImmutableContentStore content)
    : IReactor,
        IReactorHandler<DueControlOccurrencesGenerated>
{
    public const string WorkloadName = "ControlOccurrenceFanOutV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<DueControlOccurrencesGenerated> context, CancellationToken ct)
    {
        var selected = context.Trigger;
        if (selected.Operation.Owner != context.Source.Stream ||
            context.Source.Stream.Realm != selected.TenantId.ToString() || context.Source.Stream.Area != TypeIIPeriod.Area ||
            context.Source.Stream.Resource != selected.SubjectId.ToString() ||
            selected.Operation.RootOperationId != selected.Operation.LogicalId ||
            selected.Operation.CommandKind != nameof(GenerateDueControlOccurrences))
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "The occurrence selection belongs to another exact source owner or root operation.", false));
        ControlOccurrenceSelectionManifest manifest;
        try
        {
            manifest = await content.ReadJsonAsync<ControlOccurrenceSelectionManifest>(
                context.Source.Stream.Realm, selected.CreationIntentManifest, ct).ConfigureAwait(false);
            if (manifest.Selections is null)
                throw new ImmutableContentIntegrityException("The occurrence selection manifest is incomplete.");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The selection manifest cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }

        _ = await process.StartAsync(ControlOccurrenceFanOut.ProcessName, context, selected.CreationIntentManifest,
            manifest.Selections.Select(static selection => selection.OccurrenceId.ToString()),
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
