using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.Processes.Models;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>
///     Builds <see cref="MaterializeAuditorSampleSelection" /> for a sample selection admission of
///     <c>IndependentChildMaterialization</c>; its frozen intent is the <see cref="AuditorSampleSelectionIntent" />.
/// </summary>
sealed class AuditorSampleSelectionMaterializationReceiver : IChildMaterializationReceiver
{
    public string Receiver => nameof(MaterializeAuditorSampleSelection);

    public async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep processStep, IServiceProvider services,
        CancellationToken ct)
    {
        var record = processStep.Record;
        if (processStep.Target is null || record.Source.Stream.Area != AuditorRequest.Area ||
            record.Intent.Schema != AuditorSampleSelectionIntent.Schema)
            return null;
        var tenant = Uuid.Parse(record.Key.Realm, CultureInfo.InvariantCulture);
        AuditorSampleSelectionIntent intent;
        try
        {
            intent = await AuditorContent.ReadAsync<AuditorSampleSelectionIntent>(
                services.GetRequiredService<IImmutableContentStore>(), tenant, record.Intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactVerificationException($"The frozen admission cannot be verified yet: {exception.Message}");
        }

        var target = new AuditorSampleSelection(tenant, intent.ProgramId, intent.RequestId, intent.SelectionId).Stream;
        return new MaterializeAuditorSampleSelection(processStep.CommandId, record.Source, target, record.Key.RootOperationId,
            (long)intent.RequestGeneration, null, record.Intent, intent.RequestId, intent.SelectionId);
    }
}
