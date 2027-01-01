using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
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
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AuditorRequests.Processes;

/// <summary>Resolves accepted terminal receiver commands from the exact first-owner stream before content reads.</summary>
static class AuditorResolutionReplay
{
    public static async Task<Result<ReceiverOutcome>?> ResolveAsync(IDomainEventReader events,
        AbortAuditorRequestResolution command, CancellationToken ct)
    {
        var (selected, admission) = await ReadAsync(events, command.Target, command.CommandId, command.OperationId, ct)
            .ConfigureAwait(false);
        if (selected is null)
            return null;
        if (selected is not AuditorRequestResolutionCanceled canceled || admission is null ||
            canceled.Generation != command.Generation || canceled.SourceProofs != command.FailureProof ||
            canceled.Intent != admission.Intent || canceled.Operation.CommandKind != nameof(AbortAuditorRequestResolution) ||
            canceled.Operation.CausationEventId != admission.Metadata.EventId || !Matches(canceled.Operation, admission))
            return SourceUseReceiverSupport.Permanent("The accepted cancellation belongs to another exact failure proof or admission.");
        return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(command.Target, selected));
    }

    public static async Task<Result<ReceiverOutcome>?> ResolveAsync(IDomainEventReader events,
        CompleteAuditorRequestResolution command, CancellationToken ct)
    {
        var (selected, admission) = await ReadAsync(events, command.Target, command.CommandId, command.OperationId, ct)
            .ConfigureAwait(false);
        if (selected is null)
            return null;
        if (selected is not AuditorRequestResolved resolved || admission is null ||
            command.Source != NativeFactReference.Of(command.Target, admission) || resolved.SubjectId != command.RequestId ||
            resolved.RequestGeneration != command.Generation || resolved.Change != command.Intent ||
            resolved.ResponseDispositionProofs != command.ResponseProofManifest ||
            resolved.Operation.CommandKind != nameof(CompleteAuditorRequestResolution) ||
            resolved.Operation.CausationEventId != admission.Metadata.EventId || !Matches(resolved.Operation, admission))
            return SourceUseReceiverSupport.Permanent("The accepted resolution belongs to another exact source, intent or disposition proof.");
        return SourceUseReceiverSupport.Replayed(NativeFactReference.Of(command.Target, selected));
    }

    static async Task<(DomainEvent? Selected, AuditorRequestResolutionAccepted? Admission)> ReadAsync(
        IDomainEventReader events, EventStreamAddress stream, Uuid commandId, Uuid rootId, CancellationToken ct)
    {
        if (stream.Area != AuditorRequest.Area || !Uuid.TryParse(stream.Resource, CultureInfo.InvariantCulture, out var id))
            throw Invalid("The resolution receiver target is not an exact request owner.");
        DomainEvent? selected = null;
        AuditorRequestResolutionAccepted? accepted = null;
        ulong position = 0;
        ulong version = 0;
        var ids = new HashSet<Uuid>();
        await foreach (var record in events.ReadAsync(stream, 0, ct).ConfigureAwait(false))
        {
            var fact = record.Event;
            if (record.Stream != stream || record.ResourceOffset != position++ || fact.Metadata.AggregateId != id ||
                fact.Metadata.EventId == Uuid.Empty || !ids.Add(fact.Metadata.EventId))
                throw Invalid("The receiver replay has another physical source prefix.");
            if (fact.Metadata.IsAudit)
                continue;
            if (fact.Metadata.AggregateVersion != ++version || fact is not INativeOperationFact native ||
                native.Operation.Owner != stream)
                throw Invalid("The receiver replay has another native source cut.");
            if (fact is AuditorRequestResolutionAccepted admission && admission.Operation.RootOperationId == rootId)
            {
                if (accepted is not null)
                    throw Invalid("A resolution root was admitted more than once.");
                accepted = admission;
            }
            if (native.Operation.LogicalId != commandId)
                continue;
            if (selected is not null)
                throw Invalid("A receiver command was accepted more than once.");
            selected = fact;
        }
        return (selected, accepted);
    }

    static bool Matches(OperationProvenance operation, AuditorRequestResolutionAccepted admission) =>
        operation.RootOperationId == admission.Operation.RootOperationId && operation.FirstOwner == admission.Owner &&
        operation.AffectedOwner == admission.Owner && operation.ExpectedRevisionOwner == admission.Owner &&
        operation.Actor == admission.Operation.Actor && operation.Episode == admission.Operation.Episode &&
        operation.AuthoredIntentSha256 == admission.Operation.AuthoredIntentSha256 &&
        operation.OriginalExpectedRevision == admission.Operation.OriginalExpectedRevision;
    static ImmutableContentIntegrityException Invalid(string message) => new(message);
}
