using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Persistence;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Records the denial-only receipt that one accepted staff member's directory record changed after the acceptance.
///     The command targets exactly one engagement acceptance pair and is verified against the authoritative directory
///     decision and the authoritative accepted fact it names; a receipt never reactivates an old acceptance and
///     supplies no partner evidence. The receipt is a root fact of the engagement owner whose identity derives from
///     its sources, so an exact redelivery is the same operation.
/// </summary>
sealed class RecordDirectoryIndependenceReevaluationHandler(NativeOperationExecutor operations,
    IDomainEventReader events, IAggregateReader reader, FirmStaffViews staffViews, IImmutableContentStore content,
    ITenantActivity tenants, TimeProvider clock)
    : IRequestHandler<RecordDirectoryIndependenceReevaluation>
{
    const string CommandKind = "RecordDirectoryIndependenceReevaluation";
    const string InitialEpisode = "initial";
    const string ProcessName = "directory-independence-reevaluation";

    public async ValueTask<Result> HandleAsync(IRequestContext<RecordDirectoryIndependenceReevaluation> context,
        CancellationToken ct)
    {
        var process = RecordDirectoryIndependenceReevaluationAuthorizer.Process(context);
        if (process is null)
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the named internal reconciliation workers may record directory receipts."));
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.TenantId == Uuid.Empty || request.StaffMemberId == Uuid.Empty ||
            request.UserId == Uuid.Empty || request.EngagementId == Uuid.Empty ||
            request.CommandId != RecordDirectoryIndependenceReevaluation.CommandIdOf(request.DirectoryEventId,
                request.AcceptanceEventId, request.StaffMemberId, request.UserId))
            return RefuseSource();
        var stream = new ServiceEngagementIndependence(request.TenantId, request.EngagementId).Stream;
        var now = clock.GetUtcNow();
        var actor = ActorReference.ForSystemProcess(ProcessName, ProcessName);
        var provenance = new OperationProvenance(request.CommandId, request.CommandId, null, CommandKind, actor,
            stream, InitialEpisode, null, AuthoredIntentDigest.Compute(request), now, stream,
            stream, FirstOwner: stream);
        var binding = AcceptedOperationBinding.Of(provenance);
        ImmutableContentRef? receiptContent = null;
        ImmutableContentRef? result = null;
        var outcome = await operations.ExecuteAsync(new NativeOperation<ServiceEngagementIndependence>(binding,
            () => new ServiceEngagementIndependence(request.TenantId, request.EngagementId, request.CommandId, request.AcceptanceRequestId),
            owner => owner.Acceptance, async (engagement, token) =>
            {
                if (request.AcceptanceResourceOffset >= engagement.CommittedStreamPosition)
                    return Result<FirstResponseDescriptor>.Failure(RefuseSource().Error!);
                var guard = engagement.PrepareDirectoryReevaluation();
                if (!guard.IsSuccess)
                    return Result<FirstResponseDescriptor>.Failure(guard.Error!);
                var directory = await reader.HydrateAsync(new FirmStaffRecord(request.StaffMemberId), token).ConfigureAwait(false);
                if (request.DirectoryResourceOffset >= directory.CommittedStreamPosition)
                    return Result<FirstResponseDescriptor>.Failure(RefuseSource().Error!);
                var directoryRecord = await ReadRecordAsync(directory.Stream, request.DirectoryResourceOffset, token)
                    .ConfigureAwait(false);
                var acceptedRecord = await ReadRecordAsync(engagement.Stream, request.AcceptanceResourceOffset, token)
                    .ConfigureAwait(false);
                if (directoryRecord?.Event is not FirmStaffChangeRecorded { ChangeKind: "status" } change ||
                    acceptedRecord?.Event is not (ServiceEngagementAcceptanceRecorded or ServiceEngagementStaffAssigned) ||
                    acceptedRecord.Event is not INativeOperationFact original ||
                    OriginalResult(acceptedRecord.Event) is not { } originalResult ||
                    directoryRecord.Event.Metadata.EventId != request.DirectoryEventId ||
                    acceptedRecord.Event.Metadata.EventId != request.AcceptanceEventId ||
                    original.Operation.RootOperationId != request.AcceptanceRequestId ||
                    IndependenceSourceDigest.DirectoryEvent(change) != request.DirectoryPayloadSha256 ||
                    IndependenceSourceDigest.AcceptanceSource(acceptedRecord.Event) != request.AcceptancePayloadSha256 ||
                    context.CausationId != (process == "reactor:FirmStaffStatusReevaluationV1"
                        ? request.DirectoryEventId : request.AcceptanceEventId))
                    return Result<FirstResponseDescriptor>.Failure(RefuseSource().Error!);
                var directoryHistory = await FirmStaffHistory.ReadAsync(events, directory, token).ConfigureAwait(false);
                if (!directoryHistory.Matches(change) || engagement.OperationOf(request.AcceptanceRequestId) is not
                    { Completed: { } completed } || completed.Metadata.EventId != request.AcceptanceEventId ||
                    !completed.Equals(acceptedRecord.Event) || completed.Metadata != acceptedRecord.Event.Metadata)
                    return Result<FirstResponseDescriptor>.Failure(RefuseSource().Error!);
                FirmStaffMemberView staff;
                ServiceEngagementAcceptanceView accepted;
                ServiceEngagementAcceptanceView observed;
                var realm = IndependenceContent.Realm(request.TenantId);
                try
                {
                    staff = await staffViews.ReadAsync(change, token).ConfigureAwait(false);
                    accepted = await IndependenceContent.ReadResultAsync<ServiceEngagementAcceptanceView>(content, realm,
                        originalResult, token).ConfigureAwait(false);
                    observed = engagement.AcceptanceResult is { } current
                        ? await IndependenceContent.ReadResultAsync<ServiceEngagementAcceptanceView>(content, realm, current, token)
                            .ConfigureAwait(false)
                        : accepted;
                }
                catch (ImmutableContentIntegrityException error)
                {
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        $"The directory receipt source cannot be verified: {error.Message}", error is ImmutableContentUnavailableException));
                }

                if (staff.StaffMemberId != request.StaffMemberId || staff.UserId != request.UserId ||
                    accepted.CompleteServiceHistory.Count != request.AcceptedServiceEpoch ||
                    accepted.EngagementId != request.EngagementId || accepted.TenantId != request.TenantId ||
                    !accepted.Assignments.Any(assignment => assignment.StaffMemberId == staff.StaffMemberId &&
                        assignment.UserId == staff.UserId && assignment.Practice == staff.Practice &&
                        assignment.DirectoryStaffRevision < staff.Revision && assignment.DirectoryStaffRecordedAt <= staff.RecordedAt))
                    return Result<FirstResponseDescriptor>.Failure(RefuseSource().Error!);
                if (!await tenants.IsActiveAsync(request.TenantId, token).ConfigureAwait(false))
                    return Result<FirstResponseDescriptor>.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The owning client is inactive; reconciliation remains pending.", isTransient: true));

                var source = new DirectoryStatusSourceView(request.DirectoryEventId, change.OperationId,
                    (long)change.Revision, directoryRecord.ResourceOffset, request.DirectoryPayloadSha256,
                    staff.StaffMemberId, staff.UserId, staff.Practice, staff.Revision, staff.IsActive, staff.RecordedAt);
                var unit = await content.WriteJsonAsync(realm, Uuid.CreateVersion5(request.CommandId, UnitResult.Schema),
                    UnitResult.Schema, new UnitResult(), token).ConfigureAwait(false);
                var response = new FirstResponseDescriptor(200, ImmutableContentStoreExtensions.JsonMediaType,
                    UnitResult.Schema, new StandardResponseBody(unit));
                var receipt = new DirectoryIndependenceReevaluationView(
                    Uuid.CreateVersion5(source.RequestId,
                        $"directory_reevaluation_v1:{request.TenantId}:{request.AcceptanceRequestId}:{request.EngagementId}:{staff.StaffMemberId}:{staff.UserId}"),
                    request.TenantId, source, IndependenceSourceDigest.DirectorySource(source), request.AcceptanceRequestId,
                    request.AcceptancePayloadSha256, accepted, IndependenceSourceDigest.Acceptance(accepted), observed,
                    IndependenceSourceDigest.Acceptance(observed), "review_required", true, actor, now);
                receiptContent = await content.WriteJsonAsync(realm, Uuid.CreateVersion4(),
                    "DirectoryIndependenceReevaluated.ReevaluationContent.v1", receipt, token).ConfigureAwait(false);
                result = await AdministratorTransitionEffects.UnitResultAsync(content, realm, request.CommandId, token)
                    .ConfigureAwait(false);
                return Result<FirstResponseDescriptor>.Success(response);
            }, (ServiceEngagementIndependence owner, ImmutableContentRef first) =>
                owner.RecordDirectoryReevaluation(provenance, receiptContent!, first, result!)), context, ct)
            .ConfigureAwait(false);
        if (!outcome.IsSuccess)
            return Result.Failure(outcome.Error!);
        return outcome.Value switch
        {
            AcceptedAppendResult.Committed or AcceptedAppendResult.Replayed => Result.Success,
            _ => Result.Failure(AcceptedAppendResult.ConflictError),
        };
    }

    async ValueTask<DomainEventRecord?> ReadRecordAsync(EventStreamAddress stream, ulong offset, CancellationToken ct)
    {
        await foreach (var record in events.ReadAsync(stream, offset, ct).WithCancellation(ct).ConfigureAwait(false))
            return record.Stream == stream && record.ResourceOffset == offset ? record : null;
        return null;
    }

    static ImmutableContentRef? OriginalResult(DomainEvent source) => source switch
    {
        ServiceEngagementAcceptanceRecorded recorded => recorded.OperationResult,
        ServiceEngagementStaffAssigned assigned => assigned.OperationResult,
        _ => null,
    };

    static Result RefuseSource() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "The directory receipt requires its exact authoritative cause and original client acceptance."));
}
