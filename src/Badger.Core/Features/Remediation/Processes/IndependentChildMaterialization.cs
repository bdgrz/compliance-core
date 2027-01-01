using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
namespace Badger.Features.Remediation.Processes;

/// <summary>
///     The unordered process that materializes the independent children admitted by a parent. Every admitted child kind
///     is one root and one receiver of the same single stage; this slice ships the corrective action receiver, and a
///     step whose receiver does not belong to the record's root is not built (the factory returns null), so a child kind
///     that has no reactor yet is never dispatched. A parent closure drains these before its own acquisition stage by
///     waiting on every unmaterialized action.
/// </summary>
sealed class IndependentChildMaterialization : IChildMaterializationReceiver
{
    public const string Materialize = "materialize";

    public string Receiver => nameof(MaterializeCorrectiveAction);

    public async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        // Only the corrective action receiver ships here; a child kind of another owner is dispatched by its own slice.
        if (step.Receiver != nameof(MaterializeCorrectiveAction) || step.Target is null ||
            step.Record.Source.Stream.Area != FindingAggregate.Area)
            return null;
        var record = step.Record;
        var tenant = Uuid.Parse(record.Key.Realm, System.Globalization.CultureInfo.InvariantCulture);
        var content = services.GetRequiredService<IImmutableContentStore>();
        ChildAdmissionIntent intent;
        AddCorrectiveAction authored;
        try
        {
            intent = await FindingContent.ReadAsync<ChildAdmissionIntent>(content, tenant, record.Intent, ct)
                .ConfigureAwait(false);
            authored = await FindingContent.ReadAsync<AddCorrectiveAction>(content, tenant,
                intent.CanonicalAuthoredContent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            throw new SourceFactUnavailableException($"The frozen admission is not available yet: {exception.Message}");
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new SourceFactVerificationException($"The frozen admission cannot be verified: {exception.Message}");
        }

        var target = new CorrectiveAction(tenant, authored.ProgramId, intent.ParentId, intent.ChildId).Stream;
        return new MaterializeCorrectiveAction(step.CommandId, record.Source, target, record.Key.RootOperationId,
            (long)intent.ParentGeneration, null, record.Intent, intent.ParentId, intent.ChildId);
    }
}
