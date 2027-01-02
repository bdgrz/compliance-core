using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Execution;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Records a waiver under the request identity. A waiver that is already recorded answers from its own terms, so a
///     retry is never refused because the beneficiary changed since.
/// </summary>
public sealed class RecordSeparationOfDutiesWaiverHandler(IAggregateExecutor executor, IAggregateReader reader,
    ITenantMembershipDirectoryReader memberships, TimeProvider clock)
    : IRequestHandler<RecordSeparationOfDutiesWaiver, PortiaCreateOutcome<SeparationOfDutiesWaiverView>>
{
    public async ValueTask<Result<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>> HandleAsync(
        IRequestContext<RecordSeparationOfDutiesWaiver> context, CancellationToken ct)
    {
        var request = context.Request;
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var requesterUserId))
            return Result<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>.Failure(new RequestError(
                RequestErrorKind.Unauthorized, "Waiver administration requires a Bdgrz user identity."));
        var recorded = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId, context.RequestId), ct)
            .ConfigureAwait(false);
        if (!recorded.IsRecorded && !await IsEligibleBeneficiaryAsync(request, ct).ConfigureAwait(false))
            return Result<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The waiver beneficiary must be an active tenant member."));
        var requesterMemberId = RbacIds.Member(request.TenantId, requesterUserId);
        var now = clock.GetUtcNow();
        var created = false;
        var result = await executor.ExecuteAsync(new SeparationOfDutiesWaiver(request.TenantId,
                context.RequestId), waiver =>
            {
                created = !waiver.IsRecorded;
                var failure = waiver.Record(request.Scope,
                    RbacIds.Member(request.TenantId, request.BeneficiaryUserId), requesterMemberId,
                    UserIdentityClaims.BdgrzDisplay(context.Actor, requesterUserId),
                    request.Rationale, now, request.ExpiresAt);
                return failure is null
                    ? AggregateOutcome.Commit(Result<SeparationOfDutiesWaiverView>.Success(
                        waiver.ToView(now)))
                    : AggregateOutcome.Discard(Result<SeparationOfDutiesWaiverView>.Failure(
                        new RequestError(failure.Code switch
                        {
                            CommandFailureCode.InvalidContent => RequestErrorKind.Validation,
                            CommandFailureCode.StateConflict => RequestErrorKind.Conflict,
                            _ => RequestErrorKind.Forbidden,
                        }, failure.Message!)));
            }, context, ct).ConfigureAwait(false);
        return PortiaCreateOutcomes.From(result, created);
    }

    /// <summary>A missing directory row is not evidence of absence, so the member itself answers in that case.</summary>
    async ValueTask<bool> IsEligibleBeneficiaryAsync(RecordSeparationOfDutiesWaiver request, CancellationToken ct)
    {
        if (await memberships.GetAsync(request.TenantId.ToString(), request.BeneficiaryUserId, ct)
                .ConfigureAwait(false) is { } beneficiary)
            return !beneficiary.IsSuspended && !beneficiary.IsDeprovisioned && beneficiary.Affiliation != "firm_staff";
        var member = await reader.HydrateAsync(Member.ForVerification(request.TenantId,
            RbacIds.Member(request.TenantId, request.BeneficiaryUserId)), ct).ConfigureAwait(false);
        return member.Affiliation != "firm_staff" &&
               member.IsAccessEligibleOn(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
    }
}
