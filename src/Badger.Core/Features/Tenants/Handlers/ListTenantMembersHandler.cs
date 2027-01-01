using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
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
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Queries;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Tenants.Handlers;

public sealed class ListTenantMembersHandler(ITenantMembershipDirectoryReader directory,
    IEmailAddressDirectoryReader? emails = null, IUserDisplayNameReader? profiles = null,
    IPersonMemberDisplayReader? people = null)
    : IRequestHandler<ListTenantMembers, Page<TenantMembershipView>>
{
    public async ValueTask<Result<Page<TenantMembershipView>>> HandleAsync(
        IRequestContext<ListTenantMembers> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<TenantMembershipView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The tenant member list limit must be between 1 and 200."));
        Page<TenantMembershipView> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<TenantMembershipView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The tenant member cursor is invalid."));
        }
        return page.Items.Any(member => member.TenantId != request.TenantId)
            ? Result<Page<TenantMembershipView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The tenant members were not found."))
            : Result<Page<TenantMembershipView>>.Success(new Page<TenantMembershipView>([.. await EnrichAsync(page.Items, ct).ConfigureAwait(false)], page.NextCursor));
    }

    async ValueTask<IReadOnlyList<TenantMembershipView>> EnrichAsync(
        IReadOnlyList<TenantMembershipView> members, CancellationToken ct)
    {
        var enriched = new List<TenantMembershipView>(members.Count);
        foreach (var member in members)
            enriched.Add(await MemberPresentationEnrichment.WithMemberAsync(emails, member, ct,
                profiles, people).ConfigureAwait(false));
        return enriched;
    }
}
