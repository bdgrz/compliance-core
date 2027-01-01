using Cntryl.Portia;
using Microsoft.Extensions.DependencyInjection;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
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
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.PolicyDistribution.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceFacts.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Queries;
using Badger.Features.Processes.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Processes;

/// <summary>
///     The unordered process that materializes admitted children, exactly as the design catalog defines it: one root
///     fact kind and one receiver per admitted child kind, with no ordering between receivers; a parent closure drains
///     them before it acquires its own uses. This owner ships the policy participant variant: the factory builds
///     <see cref="ApplyPolicyParticipantResult" /> for a <see cref="PolicyParticipantResultAdmitted" /> root. The root
///     kinds and receivers of the other owners are part of the catalog definition and are built by the slice that
///     ships each of them; a record can only start from a root whose reactor exists, so none is dispatched before.
/// </summary>
sealed class IndependentChildMaterialization : IChildMaterializationReceiver
{
    public const string ProcessName = "IndependentChildMaterialization";
    public const string Materialize = "materialize";

    /// <summary>The generation a materialization is bound to is the admitted parent generation, frozen in the intent.</summary>
    /// <summary>The command id the process driver derives for the receiver of one admitted child.</summary>
    public static Uuid ReceiverCommandId(Uuid rootSourceEventId, string target, string episode) =>
        Badger.Features.Kernel.Services.EffectIdentity.CommandId(rootSourceEventId, $"{ProcessName}:{nameof(ApplyPolicyParticipantResult)}",
            target, episode);

    public string Receiver => nameof(ApplyPolicyParticipantResult);

    public async ValueTask<IRequest<ReceiverOutcome>?> CreateAsync(ProcessStep step, IServiceProvider services,
        CancellationToken ct)
    {
        // Only the receiver of this owner is dispatched here; the other owners' factories join it with their slices.
        if (step.Receiver != nameof(ApplyPolicyParticipantResult) ||
            step.Record.Source.Stream.Area != PolicyDistributionCampaign.Area)
            return null;
        if (step.Target is null)
            return null;
        var record = step.Record;
        var tenantId = PolicyCampaignContent.ParseTenant(record.Key.Realm);
        var store = services.GetRequiredService<IImmutableContentStore>();
        ChildAdmissionIntent intent;
        CampaignParticipantResultKind kind;
        Uuid personId;
        try
        {
            intent = await PolicyCampaignContent.ReadAsync<ChildAdmissionIntent>(store, tenantId, record.Intent, ct)
                .ConfigureAwait(false);
            (kind, personId) = intent.ChildKind switch
            {
                AdmittedChildKind.PolicyAcknowledgement => (CampaignParticipantResultKind.PolicyAcknowledgement,
                    (await PolicyCampaignContent.ReadAsync<AcknowledgePolicy>(store, tenantId,
                        intent.CanonicalAuthoredContent, ct).ConfigureAwait(false)).PersonId),
                AdmittedChildKind.TrainingCompletion => (CampaignParticipantResultKind.TrainingCompletion,
                    (await PolicyCampaignContent.ReadAsync<RecordTrainingCompletion>(store, tenantId,
                        intent.CanonicalAuthoredContent, ct).ConfigureAwait(false)).PersonId),
                AdmittedChildKind.CampaignWaiver => (CampaignParticipantResultKind.Waiver,
                    (await PolicyCampaignContent.ReadAsync<ApproveCampaignWaiver>(store, tenantId,
                        intent.CanonicalAuthoredContent, ct).ConfigureAwait(false)).PersonId),
                _ => throw new InvalidOperationException($"{intent.ChildKind} is not a campaign participant result."),
            };
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new SourceFactVerificationException(
                $"The frozen admission cannot be verified yet: {exception.Message}");
        }

        var target = PolicyCampaignParticipant.StreamOf(tenantId, intent.ParentId, personId);
        if (target.Resource != step.Target)
            throw new InvalidOperationException($"{step.Target} is not the participant of the frozen admission.");
        return new ApplyPolicyParticipantResult(step.CommandId, record.Source, target, record.Key.RootOperationId,
            (long)intent.ParentGeneration, null, record.Intent, intent.ParentId, personId, kind);
    }
}
