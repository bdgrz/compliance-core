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

public sealed class RecordSeparationOfDutiesWaiverHandler(IAggregateExecutor executor,
    ITenantMembershipDirectoryReader memberships, TimeProvider clock)
    : IRequestHandler<RecordSeparationOfDutiesWaiver, PortiaCreateOutcome<SeparationOfDutiesWaiverView>>
{
    public async ValueTask<Result<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>> HandleAsync(
        IRequestContext<RecordSeparationOfDutiesWaiver> context, CancellationToken ct)
    {
        var request = context.Request;
        var beneficiary = await memberships.GetAsync(request.TenantId.ToString(),
            request.BeneficiaryUserId, ct).ConfigureAwait(false);
        if (beneficiary is null || beneficiary.IsSuspended || beneficiary.IsDeprovisioned ||
            beneficiary.Affiliation == "firm_staff")
            return Result<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The waiver beneficiary must be an active tenant member."));
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var requesterUserId))
            return Result<PortiaCreateOutcome<SeparationOfDutiesWaiverView>>.Failure(new RequestError(
                RequestErrorKind.Unauthorized, "Waiver administration requires a Bdgrz user identity."));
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
}
