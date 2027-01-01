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
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The staff-record pair of the generic acquire receiver: it holds the exact registered, currently active staff content a partner evaluation pinned at admission. A stale
///     or ineligible source rejects the personal decision and fences the key through the abort path.
/// </summary>
sealed class AuthorizeFirmStaffRecordEngagementUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier)
    : EngagementUseAuthorizeHandler<FirmStaffRecord, AuthorizeFirmStaffRecordEngagementUse>(reader, executor, content, clock, verifier)
{
    protected override string CommandKind => nameof(AuthorizeFirmStaffRecordEngagementUse);

    protected override FirmStaffRecord Open(AuthorizeFirmStaffRecordEngagementUse request, Uuid selectedCommandId) =>
        new(request.SourceOwnerId, selectedCommandId);

    protected override async ValueTask<Result> VerifyPinnedAsync(FirmStaffRecord owner,
        SourceUseRequirement requirement, CancellationToken ct)
    {
        if (!owner.IsRegistered)
            return Waiting("The staff registration is not visible yet.");
        if (!IsPinned(owner, requirement))
            return Stale("The staff record changed after the decision was admitted.");
        FirmStaffMemberView staff;
        try
        {
            staff = await FirmStaffContent.ReadStaffAsync(Content, requirement.RequiredFacts, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Stale($"The pinned staff content cannot be verified: {exception.Message}");
        }

        return staff.IsActive && staff.StaffMemberId == owner.StaffMemberId
            ? Result.Success
            : Stale("The partner is not active firm staff.");
    }

    protected override bool IsPinned(FirmStaffRecord owner, SourceUseRequirement requirement) =>
        owner.Latest is { } latest && latest.Metadata.EventId == requirement.ContentEvent.EventId &&
        owner.Revision == requirement.ResourceRevision;

    protected override Func<FirmStaffRecord, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (FirmStaffRecord owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeEngagementUse(provenance, intent, generation);
}
