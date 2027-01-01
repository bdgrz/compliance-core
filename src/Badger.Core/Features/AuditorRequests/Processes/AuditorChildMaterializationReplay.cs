using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Processes;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AuditorRequests.Aggregates;
using Badger.Features.AuditorRequests.Commands;
using Badger.Features.AuditorRequests.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>Resolves a trusted receiver's original exact native result before reading mutable or unavailable bodies.</summary>
static class AuditorChildMaterializationReplay
{
    public static async ValueTask<Result<ReceiverOutcome>?> ResolveAsync(IDomainEventReader events,
        NativeFactReference source, EventStreamAddress target, Uuid tenant, Uuid requestId, Uuid childId,
        Uuid commandId, Uuid operationId, long generation, ImmutableContentRef intent, AdmittedRequestChildKind kind,
        CancellationToken ct)
    {
        var area = kind switch
        {
            AdmittedRequestChildKind.Response => AuditorResponse.Area,
            AdmittedRequestChildKind.Comment => AuditorFeedbackThread.Area,
            AdmittedRequestChildKind.SampleSelection => AuditorSampleSelection.Area,
            _ => string.Empty,
        };
        if (target.Area != area || target.Realm != tenant.ToString() ||
            !Uuid.TryParse(target.Resource, CultureInfo.InvariantCulture, out var identity))
            return SourceUseReceiverSupport.Permanent("The materialization target is not an exact scoped child owner.");
        DomainEvent? created = null;
        DomainEvent? selected = null;
        ulong position = 0;
        ulong version = 0;
        var ids = new HashSet<Uuid>();
        await foreach (var record in events.ReadAsync(target, 0, ct).ConfigureAwait(false))
        {
            var fact = record.Event;
            if (record.Stream != target || record.ResourceOffset != position++ || fact.Metadata.AggregateId != identity ||
                fact.Metadata.EventId == Uuid.Empty || !ids.Add(fact.Metadata.EventId))
                throw Invalid("The child replay history has another exact physical source prefix.");
            if (fact.Metadata.IsAudit)
                continue;
            if (fact.Metadata.AggregateVersion != ++version || fact is not INativeOperationFact native ||
                native.Operation.Owner != target)
                throw Invalid("The child replay history has another exact native source cut.");
            if (fact is AuditResponseDraftCreated or AuditorRequestCommentRecorded or SampleSelectionRecorded)
            {
                if (created is not null)
                    throw Invalid("A child has multiple native materializations.");
                created = fact;
            }
            if (native.Operation.LogicalId != commandId)
                continue;
            if (selected is not null)
                throw Invalid("A child receiver command is accepted more than once.");
            selected = fact;
        }
        if (created is null)
            return null;
        var valid = selected is not null && ReferenceEquals(selected, created) && (selected switch
        {
            AuditResponseDraftCreated response => kind == AdmittedRequestChildKind.Response &&
                response.TenantId == tenant && response.SubjectId == childId && response.Revision == 1 && response.Change == intent,
            AuditorRequestCommentRecorded comment => kind == AdmittedRequestChildKind.Comment &&
                comment.TenantId == tenant && comment.SubjectId == childId && comment.Revision == 1 && comment.Change == intent,
            SampleSelectionRecorded selection => kind == AdmittedRequestChildKind.SampleSelection &&
                selection.TenantId == tenant && selection.SubjectId == childId && selection.Revision == 1 && selection.Change == intent,
            _ => false,
        });
        if (!valid)
            return SourceUseReceiverSupport.Permanent("The child was materialized by another exact command or intent.");
        var operation = ((INativeOperationFact)selected!).Operation;
        var parent = new EventStreamAddress(tenant.ToString(), AuditorRequest.Area, requestId.ToString());
        var commandKind = kind switch
        {
            AdmittedRequestChildKind.Response => nameof(MaterializeAuditorResponse),
            AdmittedRequestChildKind.Comment => nameof(MaterializeAuditorComment),
            _ => nameof(MaterializeAuditorSampleSelection),
        };
        if (source.Stream != parent || operation.CommandKind != commandKind || operation.RootOperationId != operationId ||
            operation.CausationEventId != source.EventId || (operation.FirstOwner ?? operation.Owner) != parent ||
            operation.AffectedOwner != target || operation.ExpectedRevisionOwner != target)
            return SourceUseReceiverSupport.Permanent("The accepted child belongs to another exact admission or first owner.");
        await foreach (var record in events.ReadAsync(parent, 0, ct).ConfigureAwait(false))
        {
            if (record.Event.Metadata.EventId != source.EventId)
                continue;
            var admission = record.Event;
            var matching = admission switch
            {
                AuditorResponseAdmitted response => kind == AdmittedRequestChildKind.Response && response.Owner == parent &&
                    response.Generation == generation && response.Intent == intent,
                AuditorCommentAdmitted comment => kind == AdmittedRequestChildKind.Comment && comment.Owner == parent &&
                    comment.Generation == generation && comment.Intent == intent,
                AuditorSampleSelectionAdmitted selection => kind == AdmittedRequestChildKind.SampleSelection && selection.Owner == parent &&
                    selection.Generation == generation && selection.Intent == intent,
                _ => false,
            };
            if (!matching || record.Stream != parent || admission.Metadata.IsAudit ||
                admission.Metadata.AggregateId != requestId || admission.Metadata.AggregateVersion != source.AggregateVersion ||
                admission is not INativeOperationFact native || native.Operation.LogicalId != childId ||
                native.Operation.RootOperationId != operationId || native.Operation.Owner != parent ||
                operation.Actor != native.Operation.Actor || operation.Episode != native.Operation.Episode ||
                operation.AuthoredIntentSha256 != native.Operation.AuthoredIntentSha256 ||
                operation.OriginalExpectedRevision != native.Operation.OriginalExpectedRevision)
                return SourceUseReceiverSupport.Permanent("The replay source differs from the exact original native admission.");
            return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(target, selected!));
        }
        return SourceUseReceiverSupport.Transient("The original admitted child source is not visible yet.");
    }

    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
