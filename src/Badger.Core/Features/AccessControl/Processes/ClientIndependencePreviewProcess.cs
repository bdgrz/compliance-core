using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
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
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     The unordered client independence preview process: one receiver materializes the immutable preview on the
///     decision owner of the admitted evaluation, from the frozen intent only. There is no abort, because an admitted
///     evaluation can always be computed from its frozen inputs.
/// </summary>
static class ClientIndependencePreviewProcess
{
    public const string Materialize = "materialize";

    public static ProcessDefinition Definition() => new(ClientIndependencePreviewEffects.ProcessName,
        [nameof(ClientIndependenceEvaluationAdmitted)], false,
        [new ProcessStageDefinition(Materialize, [nameof(MaterializeClientIndependencePreview)])], [], Receiver);

    /// <summary>The evaluation is the root operation; its decision owner lives in the realm of the client tenant.</summary>
    static ValueTask<IRequest<ReceiverOutcome>?> Receiver(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        var record = step.Record;
        var tenantId = Uuid.Parse(record.Key.Realm, CultureInfo.InvariantCulture);
        var evaluationId = record.Key.RootOperationId;
        return ValueTask.FromResult<IRequest<ReceiverOutcome>?>(step.Receiver switch
        {
            nameof(MaterializeClientIndependencePreview) => new MaterializeClientIndependencePreview(step.CommandId,
                record.Source, new ClientIndependenceDecision(tenantId, evaluationId).Stream, evaluationId,
                ClientIndependencePreviewEffects.Generation, null, record.Intent, evaluationId),
            _ => throw new InvalidOperationException($"{step.Receiver} is not a preview receiver."),
        });
    }
}
