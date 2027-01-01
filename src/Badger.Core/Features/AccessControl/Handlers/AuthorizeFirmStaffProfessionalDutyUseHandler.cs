using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The staff-record pair of the generic acquire receiver: it holds the exact registered, currently active staff
///     content a recording pinned at admission. A stale or inactive record rejects the change and fences the key.
/// </summary>
sealed class AuthorizeFirmStaffProfessionalDutyUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, ProfessionalDutyChangeVerifier verifier,
    ProfessionalDutyFences fences)
    : AuthorizeSourceUseHandler<FirmStaffRecord, AuthorizeFirmStaffProfessionalDutyUse>(reader, executor, content,
        clock)
{
    protected override FirmStaffRecord Open(AuthorizeFirmStaffProfessionalDutyUse request, Uuid selectedCommandId) =>
        new(request.SourceOwnerId, selectedCommandId);

    protected override async ValueTask<Result<SourceUseSource>> VerifyAsync(
        AuthorizeFirmStaffProfessionalDutyUse request, CancellationToken ct)
    {
        var change = await verifier.VerifyAsync(request.Source, request.Intent, request.OperationId,
            request.CommandId, ct).ConfigureAwait(false);
        if (change.Error is not null)
            return Result<SourceUseSource>.Failure(change.Error);
        var (intent, owner) = (change.Intent!, change.Owner!);
        if (intent.StaffEligibility is not { } requirement ||
            Uuid.Parse(requirement.SourceOwner.Resource, CultureInfo.InvariantCulture) != request.SourceOwnerId ||
            requirement.ContentEvent.EventId != request.SourceContentEventId ||
            requirement.ResourceRevision != request.ExpectedContentRevision ||
            intent.DesignationId != request.DesignationId || request.Generation != ProfessionalDutyEffects.Generation)
            return Result<SourceUseSource>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The authorization differs from the frozen staff use requirement.", false));
        var superseded = owner.IsRejected(request.OperationId) ? "The change was rejected."
            : owner.IsApplied(request.OperationId) ? "The change already applied."
            : null;
        return Result<SourceUseSource>.Success(new SourceUseSource(intent.Header, request.Intent,
            ProfessionalDutyRules.StaffUseKey(request.OperationId, owner.Stream, requirement), requirement,
            nameof(AuthorizeFirmStaffProfessionalDutyUse), null, superseded)
        {
            RequiresAbort = owner.IsRejected(request.OperationId),
        });
    }

    protected override async ValueTask<Result> VerifyPinnedAsync(FirmStaffRecord owner,
        SourceUseRequirement requirement, CancellationToken ct)
    {
        if (!owner.IsRegistered)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The staff registration is not visible yet.", true));
        if (!IsPinned(owner, requirement))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The staff record changed after the change was accepted.", false));
        FirmStaffMemberView staff;
        try
        {
            staff = await FirmStaffContent.ReadStaffAsync(Content, requirement.RequiredFacts, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The pinned staff content cannot be verified: {exception.Message}", false));
        }

        return staff.IsActive && staff.StaffMemberId == owner.StaffMemberId
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The staff member is not active; a designation requires active canonical staff.", false));
    }

    protected override bool IsPinned(FirmStaffRecord owner, SourceUseRequirement requirement) =>
        owner.Latest is { } latest && latest.Metadata.EventId == requirement.ContentEvent.EventId &&
        owner.Revision == requirement.ResourceRevision;

    protected override Func<FirmStaffRecord, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (FirmStaffRecord record, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            record.AuthorizeProfessionalDutyUse(provenance, intent, generation);

    protected override async ValueTask<Result<ReceiverOutcome>> RefuseAsync(AuthorizeFirmStaffProfessionalDutyUse request,
        SourceUseSource source, string reason, IExecutionContext context, CancellationToken ct)
    {
        var change = await verifier.VerifyAsync(request.Source, request.Intent, request.OperationId,
            request.CommandId, ct).ConfigureAwait(false);
        return change.Error is not null
            ? Result<ReceiverOutcome>.Failure(change.Error)
            : await fences.RejectAndFenceAsync(change, request.Source, request.Intent, reason, context, ct)
                .ConfigureAwait(false);
    }
}
