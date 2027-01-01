using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Evidence.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Models;
using Badger.Execution;
namespace Badger.Features.Workforce.Handlers;

public sealed class RecordWorkforceSourceObservationHandler(IAggregateExecutor executor,
    IAggregateReader reader, WorkforceSourceTargets targets, TimeProvider clock, IPermissionAuthorizer permissions)
    : IRequestHandler<RecordWorkforceSourceObservation, PortiaCreateOutcome<WorkforceSourceRegistration>>
{
    public async ValueTask<Result<PortiaCreateOutcome<WorkforceSourceRegistration>>> HandleAsync(
        IRequestContext<RecordWorkforceSourceObservation> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Source is null)
            return Result<PortiaCreateOutcome<WorkforceSourceRegistration>>.Failure(new RequestError(RequestErrorKind.Validation,
                "A source identity is required."));
        var id = WorkforceSourceObservation.IdFor(request.TenantId, request.Source);
        var existing = await reader.HydrateAsync(new WorkforceSourceObservation(request.TenantId, id), ct)
            .ConfigureAwait(false);
        var access = await WorkforceSourceComparisonAccess.CheckAsync(permissions, request.TenantId,
            context.Actor, request.TargetKind == "work_relationship" || request.Facts is { WorkRelationship: not null } ||
                           existing.Observation?.TargetKind == "work_relationship", ct).ConfigureAwait(false);
        if (!access.IsSuccess)
            return Result<PortiaCreateOutcome<WorkforceSourceRegistration>>.Failure(access.Error);
        if (!existing.IsRecorded)
        {
            var target = await targets.GetAsync(request.TenantId, request.TargetKind, request.TargetId, ct)
                .ConfigureAwait(false);
            if (!target.IsSuccess)
                return Result<PortiaCreateOutcome<WorkforceSourceRegistration>>.Failure(target.Error);
            if (request.ExpectedTargetRevision != target.Value.Revision)
                return Result<PortiaCreateOutcome<WorkforceSourceRegistration>>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The canonical workforce revision changed; preview the current record before observing it."));
        }
        var created = false;
        var result = await executor.ExecuteAsync(new WorkforceSourceObservation(request.TenantId, id),
            observation =>
            {
                created = !observation.IsRecorded;
                return AggregateOutcome.CommitOnSuccess(observation.Record(request.Source,
                    request.TargetKind, request.TargetId, request.ExpectedTargetRevision, request.Facts,
                    request.ObservedAt, WorkforceActor.From(context), clock.GetUtcNow()));
            }, context, ct).ConfigureAwait(false);
        return PortiaCreateOutcomes.From(result, created);
    }
}
