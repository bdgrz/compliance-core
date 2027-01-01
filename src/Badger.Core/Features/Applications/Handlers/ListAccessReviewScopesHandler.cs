using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Applications.Queries;
using Badger.Features.Applications.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Applications.Handlers;

/// <summary>
/// Joins the application's projected instances with the projected scope histories. Both
/// projections must have reached their sources, so an unresolved status never reflects lag.
/// </summary>
public sealed class ListAccessReviewScopesHandler(IApplicationDirectoryReader directory,
    SystemInstanceReadConsistency consistency, IAccessReviewScopeDirectoryReader scopes,
    IDomainEventReader events, TimeProvider clock,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<ListAccessReviewScopes, Page<AccessReviewScopeStatusView>>
{
    public async ValueTask<Result<Page<AccessReviewScopeStatusView>>> HandleAsync(
        IRequestContext<ListAccessReviewScopes> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Failure(RequestErrorKind.Validation,
                "The access-review scope list limit must be between 1 and 200.");
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        var canReadApplication = await visibility.CanReadApplicationAsync(request.TenantId,
            userId, request.ApplicationId, ct).ConfigureAwait(false);
        Page<SystemInstanceView> instances;
        try
        {
            instances = await VisibleApplicationPage.ReadAsync(request.Limit ?? 50,
                request.Cursor,
                (limit, cursor) => directory.ListInstancesAsync(request.TenantId,
                    request.ApplicationId, limit, cursor, ct),
                item => visibility.CanReadSystemInstanceAsync(request.TenantId, userId,
                    item.ApplicationId, item.SystemInstanceId, ct),
                item => item.TenantId == request.TenantId &&
                        item.ApplicationId == request.ApplicationId);
        }
        catch (KvDirectoryQueryException)
        {
            return Failure(RequestErrorKind.Validation,
                "The access-review scope cursor is invalid.");
        }
        catch (VisibleApplicationPage.ForeignDirectoryItemException)
        {
            return Failure(RequestErrorKind.NotFound, "The system instances were not found.");
        }
        if (!canReadApplication && instances.Items.Length == 0)
            return Failure(RequestErrorKind.NotFound, "The system instances were not found.");

        var freshness = await consistency.EnsureAsync(request.TenantId, request.ApplicationId,
            null, null, null, ct).ConfigureAwait(false);
        if (!freshness.IsSuccess)
            return Result<Page<AccessReviewScopeStatusView>>.Failure(freshness.Error);
        var checkpoint = await scopes.LoadCheckpointAsync(request.TenantId, ct)
            .ConfigureAwait(false);
        await using (var pending = events.ReadAsync(
                         AccessReviewScopeStreams.TenantPattern(request.TenantId),
                         checkpoint.Cursor, ct).GetAsyncEnumerator(ct))
        {
            if (await pending.MoveNextAsync().ConfigureAwait(false))
                return Failure(RequestErrorKind.Conflict,
                    "The access-review scope projection has not reached the source.", true);
        }
        var asOf = request.AsOf ?? clock.GetUtcNow();
        var items = new List<AccessReviewScopeStatusView>(instances.Items.Length);
        foreach (var instance in instances.Items)
        {
            if (instance.TenantId != request.TenantId ||
                instance.ApplicationId != request.ApplicationId)
                return Failure(RequestErrorKind.NotFound, "The system instances were not found.");
            var record = await scopes.GetAsync(request.TenantId, instance.SystemInstanceId, ct)
                .ConfigureAwait(false);
            if (record is not null && (record.TenantId != request.TenantId ||
                                       record.ApplicationId != request.ApplicationId))
                return Failure(RequestErrorKind.NotFound, "The system instances were not found.");
            items.Add(AccessReviewScopeStatus.Evaluate(instance, record?.Decisions ?? [], asOf));
        }
        return Result<Page<AccessReviewScopeStatusView>>.Success(
            new Page<AccessReviewScopeStatusView>([.. items], instances.NextCursor));
    }

    static Result<Page<AccessReviewScopeStatusView>> Failure(RequestErrorKind kind,
        string message, bool transient = false) =>
        Result<Page<AccessReviewScopeStatusView>>.Failure(new RequestError(kind, message,
            isTransient: transient));
}
