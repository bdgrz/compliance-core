using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Exports.Commands;
using Badger.Features.Readiness.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Readiness.Authorizers;

/// <summary>Protects existing advisor feedback while leaving shared management readiness reads under ordinary grants.</summary>
sealed class ReadinessAnnotationCompartmentAuthorizer(ITenantMembershipDirectoryReader memberships,
    ClientCompartmentIndependenceGuard independence, ProfessionalAdvisoryReadAccess professionalAccess)
    : IRequestAuthorizer<ListReadinessAnnotations>
{
    public async ValueTask<Result> AuthorizeAsync(IRequestContext<ListReadinessAnnotations> context,
        CancellationToken ct)
    {
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId) || RequestActor.IsSystem(context.Actor))
            return Result.Failure(new RequestError(RequestErrorKind.Unauthorized,
                "Advisory feedback requires an attributable Bdgrz user."));
        var tenantId = context.Request.TenantId;
        var membership = await memberships.GetAsync(tenantId.ToString(), userId, ct).ConfigureAwait(false);
        var clientMember = membership is not null && membership.TenantId == tenantId &&
            membership.UserId == userId && !membership.IsSuspended && !membership.IsDeprovisioned &&
            membership.Affiliation != "firm_staff";
        var assignedProfessional = !clientMember && await professionalAccess.CanReadAsync(tenantId,
            context.Request.ProgramId, userId, ct).ConfigureAwait(false);
        if (!clientMember && !assignedProfessional)
            return Result.Failure(new RequestError(membership is null || membership.TenantId != tenantId ||
                membership.UserId != userId || membership.IsSuspended || membership.IsDeprovisioned
                    ? RequestErrorKind.NotFound : RequestErrorKind.Forbidden,
                "The tenant was not found."));
        return await independence.CanReadAsync(tenantId, userId, RecordCompartment.AdvisoryWorkingNotes, ct)
            .ConfigureAwait(false)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Actual Attest assignment history prevents reading this client's advisory working notes."));
    }
}
