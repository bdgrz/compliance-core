using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Commands;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Handlers;

public sealed class InviteGuestConsultantHandler(TenantInvitationAdmission admission,
    IProgramResourceScopeResolver programScopes) : IRequestHandler<InviteGuestConsultant>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<InviteGuestConsultant> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var invitedBy))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Guest invitations require a Bdgrz user identity."));
        if (request.TenantId == Uuid.Empty || request.ProgramIds is not { Count: > 0 } programIds ||
            programIds.Any(id => id == Uuid.Empty) ||
            programIds.Distinct().Count() != programIds.Count)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A guest invitation requires distinct program scopes in one organization."));

        foreach (var programId in programIds)
        {
            if (!await programScopes.IsTenantProgramAsync(request.TenantId, programId, ct)
                    .ConfigureAwait(false))
                return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                    "A guest invitation program was not found in this organization."));
        }

        return await admission.AdmitAsync(context, request.InvitationId, request.TenantId,
            nameof(InviteGuestConsultant), AuthoredIntentDigest.Compute(request), TenantInvitationTerms.ForGuest(
                request.EmailAddress, programIds, request.ExpiresOn, invitedBy,
                UserIdentityClaims.BdgrzDisplay(context.Actor, invitedBy)), ct).ConfigureAwait(false);
    }
}
