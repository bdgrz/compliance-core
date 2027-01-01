using System.Globalization;
using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
namespace Badger.Features.Tenants.Handlers;

public sealed class ListMyTenantsHandler(
    ITenantDirectory activeTenants,
    ITenantMembershipDirectoryReader memberships,
    ITenantDirectoryReader tenants,
    IAggregateReader reader, TimeProvider? clock = null)
    : IRequestHandler<ListMyTenants, Page<TenantMembershipSummary>>
{
    const int DefaultLimit = 50;
    const int MaxLimit = 200;

    public async ValueTask<Result<Page<TenantMembershipSummary>>> HandleAsync(
        IRequestContext<ListMyTenants> context,
        CancellationToken ct)
    {
        // ListMyTenantsAuthorizer guarantees this before the handler ever runs.
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException(
                "ListMyTenantsAuthorizer must reject requests without a Bdgrz user identity.");

        var request = context.Request;
        var asOfDate = DateOnly.FromDateTime((clock ?? TimeProvider.System).GetUtcNow().UtcDateTime);
        if (request.Limit is < 1 or > MaxLimit)
            return Result<Page<TenantMembershipSummary>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The tenant membership list limit must be between 1 and 200."));
        string? cursor = null;
        if (request.Cursor is not null)
        {
            if (!Uuid.TryParse(request.Cursor, CultureInfo.InvariantCulture, out var cursorId))
                return Result<Page<TenantMembershipSummary>>.Failure(new RequestError(
                    RequestErrorKind.Validation, "The tenant membership cursor is invalid."));
            cursor = cursorId.ToString();
        }
        var limit = request.Limit ?? DefaultLimit;

        // GetActiveTenantsAsync has no ordering guarantee (it folds a HashSet), so the scan itself
        // has to sort lexicographically by tenant ID before a "resume after this ID" cursor means
        // anything — same convention KvDirectory cursors already use everywhere else.
        var ordered = new List<TenantId>();
        await foreach (var tenantId in activeTenants.GetActiveTenantsAsync(ct))
        {
            ordered.Add(tenantId);
        }

        ordered.Sort(static (left, right) => string.CompareOrdinal(left.Value, right.Value));

        var items = new List<TenantMembershipSummary>();
        string? nextCursor = null;
        for (var index = 0; index < ordered.Count; index++)
        {
            var tenantId = ordered[index];
            if (cursor is not null && string.CompareOrdinal(tenantId.Value, cursor) <= 0)
            {
                continue;
            }

            if (items.Count >= limit)
            {
                nextCursor = ordered[index - 1].Value;
                break;
            }

            if (!await memberships.IsMemberAsync(tenantId.Value, userId, ct))
            {
                continue;
            }

            // A membership row can briefly outrun the tenant directory's own projector; skip rather
            // than fail — it self-heals once TenantDirectory catches up.
            var resolvedTenantId = Uuid.Parse(tenantId.Value, CultureInfo.InvariantCulture);
            var tenant = await tenants.GetAsync(resolvedTenantId, ct);
            if (tenant is null)
                continue;
            if (tenant.TenantId != resolvedTenantId)
                return Result<Page<TenantMembershipSummary>>.Failure(new RequestError(
                    RequestErrorKind.NotFound, "The tenant was not found."));
            // A suspension can outrun the membership projection or commit while tenant metadata
            // is read. Use the tenant-addressed member stream at the final disclosure point.
            var member = await reader.HydrateAsync(new Member(resolvedTenantId, userId), ct)
                .ConfigureAwait(false);
            if (!member.IsAccessEligibleOn(asOfDate))
                continue;
            var designationId = Uuid.Empty;
            if (member.IsPrimary)
            {
                var primaries = await reader.HydrateAsync(new PrimaryOrgAdmins(resolvedTenantId), ct)
                    .ConfigureAwait(false);
                if (primaries.HasDesignated(userId, member.MembershipEpisodeId, member.PrimaryDesignationId))
                    designationId = member.PrimaryDesignationId;
                var current = await reader.HydrateAsync(new Member(resolvedTenantId, userId), ct)
                    .ConfigureAwait(false);
                if (!current.IsAccessEligibleOn(asOfDate) || current.MembershipEpisodeId != member.MembershipEpisodeId)
                    continue;
                if (current.PrimaryDesignationId != designationId)
                    designationId = Uuid.Empty;
            }
            items.Add(new TenantMembershipSummary(tenant.TenantId, tenant.Name, tenant.Slug,
                tenant.Status, member.MembershipEpisodeId, designationId));
        }

        return Result<Page<TenantMembershipSummary>>.Success(new Page<TenantMembershipSummary>([.. items], nextCursor));
    }
}
