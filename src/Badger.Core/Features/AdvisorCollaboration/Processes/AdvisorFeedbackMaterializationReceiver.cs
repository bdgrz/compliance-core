using System.Globalization;
using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
namespace Badger.Features.AdvisorCollaboration.Processes;

/// <summary>
///     Builds the <see cref="MaterializeAdvisorFeedback" /> receiver step of <c>IndependentChildMaterialization</c> from
///     the frozen admission of a feedback fact. A step whose record does not come from a handoff is not built.
/// </summary>
sealed class AdvisorFeedbackMaterializationReceiver : IChildMaterializationReceiver
{
    public string Receiver => nameof(MaterializeAdvisorFeedback);

    public async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(services);
        if (step.Target is null || step.Record.Source.Stream.Area != AdvisorHandoff.Area)
            return null;
        var record = step.Record;
        var tenant = Uuid.Parse(record.Key.Realm, CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        ChildAdmissionIntent intent;
        RecordAdvisorFeedback authored;
        try
        {
            intent = await AdvisorContent.ReadAsync<ChildAdmissionIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
            authored = await AdvisorContent.ReadAsync<RecordAdvisorFeedback>(content, tenant,
                intent.CanonicalAuthoredContent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactVerificationException($"The frozen admission cannot be verified yet: {exception.Message}");
        }

        var target = new AdvisorFeedbackThread(tenant, authored.ProgramId, intent.ParentId, intent.ChildId).Stream;
        return new MaterializeAdvisorFeedback(step.CommandId, record.Source, target, record.Key.RootOperationId,
            (long)intent.ParentGeneration, null, record.Intent, intent.ParentId, intent.ChildId);
    }
}
