using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Contracts;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Tenants.Commands;
namespace Badger.Features.Tenants.Handlers;

/// <summary>
///     Requests a tenant slug change as a native operation on the tenant owner. The exact retry is resolved from the
///     tenant's accepted facts before any mutable state is read, a changed intent under the same command id conflicts,
///     and a new operation must expect the tenant revision the caller observed.
/// </summary>
public sealed class ChangeTenantSlugHandler(NativeOperationExecutor operations, IAggregateReader reader,
    IImmutableContentStore content, IPlatformOperatorAccess operators, TimeProvider clock)
    : IRequestHandler<ChangeTenantSlug>
{
    const string CommandKind = "ChangeTenantSlug";
    const string CurrentEpisode = "current";

    public async ValueTask<Result> HandleAsync(IRequestContext<ChangeTenantSlug> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A tenant is required."));
        if (request.ExpectedRevision < 0 && !RequestActor.IsSystem(context.Actor))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "The expected tenant revision must not be negative."));
        if (!TenantSlugs.TryNormalize(request.Slug, out var slug, out var reason))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, reason));

        var requestedBy = await RequesterAsync(context, ct).ConfigureAwait(false);
        // The slug owner is read only as a possibly stale preflight; an exact retry is resolved from the tenant's
        // accepted facts first and never depends on it.
        var candidate = await reader.HydrateAsync(new TenantSlug(slug), ct).ConfigureAwait(false);
        var available = candidate.IsAvailableFor(request.TenantId);
        return await UnitOperations.RunAsync(operations, content, clock, context, requestedBy, request.CommandId,
            CommandKind, CurrentEpisode, request.ExpectedRevision >= 0 ? (ulong)request.ExpectedRevision : null,
            selected => new Tenant(request.TenantId, selected), tenant => tenant.Acceptance,
            tenant => tenant.NeedsCreatorActivation && !RequestActor.IsSystem(context.Actor) &&
                      requestedBy?.Kind != "platform_operator" &&
                      (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var user) || !tenant.WasRegisteredByCreator(user))
                ? Result.Failure(new RequestError(RequestErrorKind.NotFound, "The tenant was not found."))
                : available
                    ? tenant.PrepareRequestSlugChange(slug, request.ExpectedRevision)
                    : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                        "The tenant slug is already reserved or retired.")),
            (Tenant tenant, OperationProvenance operation, ImmutableContentRef response) => tenant.RequestSlugChange(operation, response, slug,
                request.ExpectedRevision, requestedBy, operation.AcceptedAt),
            Tenant.SlugUnchanged).ConfigureAwait(false);
    }

    async ValueTask<ActorReference?> RequesterAsync(IRequestContext<ChangeTenantSlug> context, CancellationToken ct)
    {
        if (RequestActor.IsSystem(context.Actor))
            return ActorReference.ForSystemProcess("system", "system");
        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return null;
        var display = UserIdentityClaims.BdgrzDisplay(context.Actor, userId);
        return await operators.IsOperatorAsync(userId, ct).ConfigureAwait(false)
            ? ActorReference.ForPlatformOperator(userId, display)
            : ActorReference.ForMember(RbacIds.Member(context.Request.TenantId, userId), display);
    }
}
