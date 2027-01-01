using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>Builds <see cref="MaterializeAuditorResponse" /> for a response admission of <c>IndependentChildMaterialization</c>.</summary>
sealed class AuditorResponseMaterializationReceiver : IChildMaterializationReceiver
{
    public string Receiver => nameof(MaterializeAuditorResponse);

    public async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep processStep, IServiceProvider services,
        CancellationToken ct)
    {
        if (await AuditorChildMaterializationReceivers.AdmissionAsync(processStep, AdmittedChildKind.AuditorResponse, services, ct)
                .ConfigureAwait(false) is not { } intent)
            return null;
        var record = processStep.Record;
        var authored = await AuditorChildMaterializationReceivers.AuthoredAsync<AuditorResponseDraftContent>(processStep,
            intent, services, ct).ConfigureAwait(false);
        var tenant = Uuid.Parse(record.Key.Realm, CultureInfo.InvariantCulture);
        var target = new AuditorResponse(tenant, authored.ProgramId, intent.ParentId, intent.ChildId).Stream;
        return new MaterializeAuditorResponse(processStep.CommandId, record.Source, target, record.Key.RootOperationId,
            (long)intent.ParentGeneration, null, record.Intent, intent.ParentId, intent.ChildId);
    }
}
