using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Records the actual staff assignment after the irreversible authorization. The revised accepted snapshot and the
///     directory snapshots the assignment relied on are derived from the frozen evidence at the server-frozen decision
///     instant, and the engagement revision advances exactly once. The completion can never precede the authorization
///     and always finishes forward.
/// </summary>
sealed class CompleteServiceEngagementStaffAssignmentHandler(EngagementCompletion completion)
    : IRequestHandler<CompleteServiceEngagementStaffAssignment, ReceiverOutcome>
{
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(
        IRequestContext<CompleteServiceEngagementStaffAssignment> context, CancellationToken ct)
    {
        var command = context.Request;
        var loaded = await completion.PrepareAsync(command.Source, command.Intent, command.OperationId,
            command.CommandId, command.Target, command.Generation, command.EngagementId, command.ServiceEpoch,
            command.CommitmentProofManifest, EngagementIndependenceOperationKind.StaffAssignment, ct)
            .ConfigureAwait(false);
        if (loaded.Error is not null)
            return Result<ReceiverOutcome>.Failure(loaded.Error);
        var (owner, operation, intent) = (loaded.Owner!, loaded.Operation!, loaded.Intent!);
        if (intent.StaffMemberId != command.StaffMemberId || intent.EffectiveFrom is not { } effectiveFrom)
            return Result<ReceiverOutcome>.Failure(EngagementAcceptanceVerifier.Permanent(
                "The completion differs from the frozen staff assignment."));
        ServiceEngagementAcceptanceView? current;
        EngagementAcceptanceEvidence evidence;
        try
        {
            current = await completion.ReadAcceptanceAsync(owner, ct).ConfigureAwait(false);
            evidence = await completion.ReadEvidenceAsync(intent, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<ReceiverOutcome>.Failure(EngagementAcceptanceVerifier.Transient(
                $"The accepted snapshot cannot be read yet: {exception.Message}"));
        }

        if (current is null || evidence.AssignedStaff is not { } assigned || assigned.StaffMemberId != command.StaffMemberId)
            return Result<ReceiverOutcome>.Failure(EngagementAcceptanceVerifier.Permanent(
                "The staff assignment relies on an accepted engagement and its frozen directory snapshot."));
        var decisionAt = operation.Authorized!.DecisionAt;
        var view = EngagementAcceptanceViews.Assigned(current, assigned, effectiveFrom, intent.Header.OriginalActor,
            decisionAt);
        var assignedContent = await completion.WriteAsync(owner.TenantId, owner.Stream, command.OperationId,
            EngagementAcceptanceEffects.AssignedStaffSchema, assigned, ct).ConfigureAwait(false);
        var partnerContent = await completion.WriteAsync(owner.TenantId, owner.Stream, command.OperationId,
            EngagementAcceptanceEffects.PartnerStaffSchema, evidence.PartnerStaff, ct).ConfigureAwait(false);
        var designationContent = await completion.WriteAsync(owner.TenantId, owner.Stream, command.OperationId,
            EngagementAcceptanceEffects.PartnerDesignationSchema, evidence.PartnerDesignation, ct)
            .ConfigureAwait(false);
        var viewReference = await completion.WriteAsync(owner.TenantId, owner.Stream, command.OperationId,
            EngagementAcceptanceEffects.AcceptanceSchema, view, ct).ConfigureAwait(false);
        var result = await completion.WriteResultAsync(owner.TenantId, owner.Stream, command.OperationId, viewReference, ct)
            .ConfigureAwait(false);
        return await completion.AppendAsync(loaded, command.CommandId,
            nameof(CompleteServiceEngagementStaffAssignment), command.Source, context,
            (fresh, provenance) => fresh.RecordStaffAssignment(provenance, assignedContent, effectiveFrom,
                partnerContent, designationContent, evidence.PartnerDutyContinuityStartRevision,
                intent.Header.OriginalActor, decisionAt, result), ct).ConfigureAwait(false);
    }
}
