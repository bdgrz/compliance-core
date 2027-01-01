using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AdvisorCollaboration.Commands;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Evidence.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.AccessControl.Authorizers;

/// <summary>Adds the permanent Attest write wall; existing membership and resource authorizers still apply.</summary>
sealed class ClientManagementMutationAuthorizer(ClientManagementIndependenceGuard independence,
    ITenantMembershipDirectoryReader memberships,
    ProfessionalAdvisoryReadAccess? professionalAdvisoryRead = null)
    : IRequestAuthorizer<IClientManagementMutationRequest>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<IClientManagementMutationRequest> context,
        CancellationToken ct)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Client management authoring requires a Bdgrz user identity."));
        if (context.Request is CorrectAdvisorFeedback correction && professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanCorrectFeedbackAsync(context.Request.TenantId,
                correction.ProgramId, correction.HandoffId, correction.FeedbackId, userId, ct)
                .ConfigureAwait(false))
            return Result.Success;
        if (context.Request is RecordAdvisorFeedback feedback)
            return professionalAdvisoryRead is not null &&
                   await professionalAdvisoryRead.CanRecordFeedbackAsync(context.Request.TenantId,
                       feedback.ProgramId, feedback.HandoffId,
                       feedback.SelectedSource ?? new AdvisorRecordVersion(feedback.RecordId,
                           feedback.RecordVersionId), userId, ct).ConfigureAwait(false)
                ? Result.Success
                : Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The shared advisor handoff was not found."));
        if (context.Request is IssueArtifactDownload download &&
            download.ProgramId is { } programId && download.AdvisorHandoffId is { } handoffId &&
            download.SelectedSource is { IsSupported: true } source &&
            source.SourceKind == AdvisorRecordVersion.EvidenceArtifactKind &&
            professionalAdvisoryRead is not null &&
            await professionalAdvisoryRead.CanReadSelectedSourceAsync(context.Request.TenantId,
                programId, handoffId, source, userId, ct).ConfigureAwait(false))
            return Result.Success;
        var membership = await memberships.GetAsync(context.Request.TenantId.ToString(), userId, ct)
            .ConfigureAwait(false);
        if (membership is null || membership.TenantId != context.Request.TenantId || membership.UserId != userId ||
            membership.IsSuspended || membership.IsDeprovisioned)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The tenant was not found."));
        return await independence.CanAuthorAsync(context.Request.TenantId, userId, ct).ConfigureAwait(false)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A person with actual Attest assignment history cannot author or approve this client's management records."));
    }
}
