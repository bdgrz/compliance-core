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
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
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
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Handlers;
using Badger.Features.SourceUse.Models;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The duty-designation pair of the generic acquire receiver: it holds the exact active engagement-partner designation a partner evaluation pinned at admission. A stale
///     or ineligible source rejects the personal decision and fences the key through the abort path.
/// </summary>
sealed class AuthorizeFirmProfessionalDutyDesignationEngagementUseHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementUseVerifier verifier)
    : EngagementUseAuthorizeHandler<FirmProfessionalDutyDesignation, AuthorizeFirmProfessionalDutyDesignationEngagementUse>(reader, executor, content, clock, verifier)
{
    protected override string CommandKind => nameof(AuthorizeFirmProfessionalDutyDesignationEngagementUse);

    protected override FirmProfessionalDutyDesignation Open(AuthorizeFirmProfessionalDutyDesignationEngagementUse request, Uuid selectedCommandId) =>
        new(request.SourceOwnerId, FirmProfessionalDuty.EngagementPartner,
            EngagementPersonalDecisionVerifier.TenantOf(request.Source.Stream), selectedCommandId);

    protected override async ValueTask<Result> VerifyPinnedAsync(FirmProfessionalDutyDesignation owner,
        SourceUseRequirement requirement, CancellationToken ct)
    {
        if (owner.Latest is null)
            return Waiting("The designation is not visible yet.");
        if (!IsPinned(owner, requirement))
            return Stale("The designation changed after the decision was admitted.");
        FirmProfessionalDutyDesignationView designation;
        try
        {
            designation = await ProfessionalDutyContent.ReadDesignationAsync(Content, requirement.RequiredFacts, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Stale($"The pinned designation content cannot be verified: {exception.Message}");
        }

        return designation is { IsActive: true, AuthorityStatus: "active", Duty: FirmProfessionalDuty.EngagementPartner } &&
            designation.UserId == owner.UserId && designation.TenantId == owner.TenantId
            ? Result.Success
            : Stale("The partner designation is not active for this client.");
    }

    protected override bool IsPinned(FirmProfessionalDutyDesignation owner, SourceUseRequirement requirement) =>
        (owner.Latest as DomainEvent)?.Metadata.EventId == requirement.ContentEvent.EventId &&
        owner.Revision == requirement.ResourceRevision;

    protected override Func<FirmProfessionalDutyDesignation, OperationProvenance, ImmutableContentRef, long, Result> GrantOperation() =>
        (FirmProfessionalDutyDesignation owner, OperationProvenance provenance, ImmutableContentRef intent, long generation) =>
            owner.AuthorizeEngagementUse(provenance, intent, generation);
}
