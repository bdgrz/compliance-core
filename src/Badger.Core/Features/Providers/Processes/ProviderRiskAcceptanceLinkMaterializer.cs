using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Providers.Services;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Commands;
namespace Badger.Features.Providers.Processes;

/// <summary>
///     Builds <see cref="MaterializeProviderRiskAcceptanceLink" /> for a process record started by a link admission.
///     Only the record whose source is the admission fact of a gap yields a command.
/// </summary>
sealed class ProviderRiskAcceptanceLinkMaterializer : IChildMaterializationReceiver
{
    public string Receiver => nameof(MaterializeProviderRiskAcceptanceLink);

    public async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep processStep, IServiceProvider services,
        CancellationToken ct)
    {
        var record = processStep.Record;
        if (processStep.Receiver != Receiver ||
            record.Source.Stream.Area != ProviderAssuranceStreams.Area)
            return null;
        var content = services.GetRequiredService<IImmutableContentStore>();
        var tenantId = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        ProviderRiskLinkIntent intent;
        try
        {
            intent = await ProviderAssuranceContent.ReadAsync<ProviderRiskLinkIntent>(content, tenantId, record.Intent,
                ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactUnavailableException($"The frozen link is not readable yet: {exception.Message}");
        }

        return new MaterializeProviderRiskAcceptanceLink(processStep.CommandId, record.Source,
            ProviderAssuranceStreams.RiskAcceptance(tenantId, intent.LinkId), intent.LinkId,
            (long)intent.GapAdmissionRevision, null, record.Intent, intent.GapId, intent.LinkId);
    }
}
