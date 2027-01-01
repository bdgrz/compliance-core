using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Readers;
using Badger.Execution;
namespace Badger.Features.Workforce.Handlers;

public sealed class RecordWorkRelationshipHandler(IAggregateExecutor executor,
    IAggregateReader reader, IPermissionAuthorizer permissions, IWorkforceObservationDirectoryReader roster,
    WorkforceObservationReadConsistency consistency, TimeProvider clock)
    : IRequestHandler<RecordWorkRelationship, PortiaCreateOutcome<WorkRelationshipRegistration>>
{
    public async ValueTask<Result<PortiaCreateOutcome<WorkRelationshipRegistration>>> HandleAsync(
        IRequestContext<RecordWorkRelationship> context, CancellationToken ct)
    {
        var actor = WorkforceActor.From(context);
        var request = context.Request;
        var terms = new WorkRelationshipTerms(request.WorkerType, request.LifecycleStatus,
            request.StartDate, request.EndDate, request.Department, request.ManagerPersonId,
            request.SponsorPersonId, request.EmploymentStatusReason);
        var invalid = await WorkRelationshipReferences.ValidateAsync(reader, request.TenantId,
            request.PersonId, terms, ct).ConfigureAwait(false);
        if (invalid is not null)
            return Result<PortiaCreateOutcome<WorkRelationshipRegistration>>.Failure(invalid);
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("WorkforceAuthorizer must reject this actor.");
        var managerChain = await FieldRestrictions.ForActorAsync(permissions, request.TenantId,
            userId, FieldClasses.WorkforceManagerChain, ct).ConfigureAwait(false);
        var personalDetails = await FieldRestrictions.ForActorAsync(permissions, request.TenantId,
            userId, FieldClasses.WorkforcePersonalDetails, ct).ConfigureAwait(false);
        RequestError? sponsorRefusal = null;
        if (request.SponsorPersonId is { } sponsorId)
        {
            var ready = await consistency.EnsureCaughtUpAsync(request.TenantId, ct).ConfigureAwait(false);
            if (!ready.IsSuccess)
                sponsorRefusal = ready.Error;
            else if (!await roster.HasActiveInternalRelationshipAsync(request.TenantId, sponsorId, ct).ConfigureAwait(false))
                sponsorRefusal = new RequestError(RequestErrorKind.Validation,
                    "The sponsor must have an active employee or contractor relationship.");
        }
        var relationshipId = WorkRelationship.IdFor(request.TenantId, request.SourceWorkerId ?? "");
        var created = false;
        var result = await executor.ExecuteAsync(new WorkRelationship(request.TenantId, relationshipId),
            relationship =>
            {
                created = !relationship.IsCreated;
                // Decide from the executor's hydrated state so a concurrent first record cannot
                // bypass this gate through an earlier missing-record read.
                if (relationship.IsCreated && (!managerChain.CanRead || !personalDetails.CanRead))
                    return AggregateOutcome.Discard(Result<WorkRelationshipRegistration>.Failure(
                        new RequestError(RequestErrorKind.Forbidden,
                            "Retrying a work relationship requires both restricted workforce field grants.")));
                // Eligibility is checked when the sponsor is first named. A later departure
                // is unsponsored work, so it must not block an exact registration retry.
                if (!relationship.IsCreated && sponsorRefusal is not null)
                    return AggregateOutcome.Discard(Result<WorkRelationshipRegistration>.Failure(sponsorRefusal));
                return AggregateOutcome.CommitOnSuccess(relationship.Record(request.PersonId,
                    request.SourceWorkerId ?? "", terms, actor, clock.GetUtcNow(), request.Source));
            }, context, ct)
            .ConfigureAwait(false);
        return PortiaCreateOutcomes.From(result, created);
    }
}
