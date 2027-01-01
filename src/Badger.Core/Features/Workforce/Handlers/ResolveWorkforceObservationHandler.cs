using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Versioning.Services;
using Badger.Features.Workforce.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Workforce.Aggregates;
using Badger.Features.Workforce.Commands;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Handlers;

/// <summary>
///     Closes an observation that currently exists for the tenant: a projected joiner, mover, or
///     leaver, or a reconciliation finding evaluated now. An already-closed observation may be
///     retried with the same closure even after its facts changed. Closure never changes access.
/// </summary>
public sealed class ResolveWorkforceObservationHandler(IAggregateExecutor executor,
    IAggregateReader reader, IWorkforceObservationDirectoryReader observations,
    WorkforceRosterReconciler reconciler, TimeProvider clock)
    : IRequestHandler<ResolveWorkforceObservation>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ResolveWorkforceObservation> context,
        CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out _))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Workforce decision requires a personal HTTP invocation."));
        var actor = WorkforceActor.From(context);
        var request = context.Request;
        var existing = await reader.HydrateAsync(
            new WorkforceObservationResolution(request.TenantId, request.ObservationId), ct)
            .ConfigureAwait(false);
        if (!existing.IsResolved)
        {
            var stored = await observations.GetAsync(request.TenantId, request.ObservationId, ct)
                .ConfigureAwait(false);
            if (stored is null || stored.TenantId != request.TenantId)
            {
                var evaluated = await reconciler.EvaluateAsync(request.TenantId, ct)
                    .ConfigureAwait(false);
                if (!evaluated.IsSuccess)
                    return Result.Failure(evaluated.Error);
                if (evaluated.Value.All(item => item.ObservationId != request.ObservationId))
                    return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                        "The workforce observation was not found."));
            }
        }
        return await executor.ExecuteAsync(
            new WorkforceObservationResolution(request.TenantId, request.ObservationId),
            resolution => CommandFailureRequestAdapter.ToOutcome(resolution.Resolve(
                request.Resolution, request.Note, actor, clock.GetUtcNow())),
            context, ct).ConfigureAwait(false);
    }
}
