using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Retention.Services;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Readers;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Retention.Handlers;

sealed class ApproveArtifactDisclosureHandler(ArtifactDisclosureAccess access,
    IAggregateExecutor executor, IAggregateReader reader, TimeProvider clock)
    : IRequestHandler<ApproveArtifactDisclosure>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ApproveArtifactDisclosure> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!PersonalHttpActor(context.Actor, context.Invocation, request.TenantId, out var actor))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Disclosure approval requires a personal HTTP decision."));
        var allowed = await access.RequireAsync(context, request.TenantId, request.ArtifactId, ct)
            .ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return allowed;
        var existing = await reader.HydrateAsync(new ArtifactDisclosure(request.TenantId,
            request.DisclosureId), ct).ConfigureAwait(false);
        if (existing.Current is not null)
            return existing.ConfirmRequest(request.ArtifactId, request.ArtifactRevision, request.Recipient,
                request.Purpose, request.Rationale, actor);
        // These reads only refuse early. The artifact owner decides the release after the request commits.
        var source = await ArtifactDisclosureSourceReader.LoadAsync(reader, request.TenantId,
            request.ArtifactId, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result.Failure(source.Error);
        if (source.Value.ArtifactRevision != request.ArtifactRevision)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The evidence artifact changed before disclosure approval."));
        var fence = await ArtifactDisclosureSourceReader.CheckAsync(reader, source.Value, ct)
            .ConfigureAwait(false);
        if (!fence.IsSuccess)
            return fence;
        allowed = await access.RequireAsync(context, request.TenantId, request.ArtifactId, ct)
            .ConfigureAwait(false);
        if (!allowed.IsSuccess)
            return allowed;
        return await executor.ExecuteAsync(new ArtifactDisclosure(request.TenantId, request.DisclosureId),
            aggregate => AggregateOutcome.CommitOnSuccess(aggregate.Request(source.Value, request.Recipient,
                request.Purpose, request.Rationale, actor, clock.GetUtcNow())), context, ct)
            .ConfigureAwait(false);
    }

    static bool PersonalHttpActor(System.Security.Claims.ClaimsPrincipal principal,
        RequestInvocation invocation, Uuid tenantId, out ActorReference actor)
    {
        actor = null!;
        if (invocation is not HttpInvocation || RequestActor.IsSystem(principal) ||
            !UserIdentityClaims.TryGetBdgrzSubject(principal, out var user))
            return false;
        actor = ActorReference.ForMember(RbacIds.Member(tenantId, user),
            UserIdentityClaims.BdgrzDisplay(principal, user));
        return true;
    }
}
