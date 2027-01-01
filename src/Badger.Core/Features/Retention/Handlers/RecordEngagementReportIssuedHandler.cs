using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Retention.Handlers;

sealed class RecordEngagementReportIssuedHandler(IAggregateExecutor executor, TimeProvider clock)
    : IRequestHandler<RecordEngagementReportIssued>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordEngagementReportIssued> context,
        CancellationToken ct)
    {
        if (context.Invocation is not HttpInvocation || RequestActor.IsSystem(context.Actor) ||
            !UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user))
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Report issuance requires an attributed personal HTTP decision.")));

        var request = context.Request;
        var now = clock.GetUtcNow();
        if (request.IssuedAt > now)
            return ValueTask.FromResult(Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A report cannot be recorded as issued in the future.")));
        var actor = ActorReference.ForMember(RbacIds.Member(request.TenantId, user),
            UserIdentityClaims.BdgrzDisplay(context.Actor, user));
        return executor.ExecuteAsync(new ArtifactEngagementHold(request.TenantId, request.HoldId), hold =>
            AggregateOutcome.CommitOnSuccess(hold.RecordReportIssued(request.EngagementId,
                request.ReportArtifactId, request.IssuerReference, actor, request.IssuedAt)), context, ct);
    }
}
