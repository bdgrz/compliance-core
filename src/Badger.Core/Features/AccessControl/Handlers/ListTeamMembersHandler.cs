using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Readers;
using Badger.Features.UserIdentities.Readers;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ListTeamMembersHandler(ITeamMemberDirectoryReader directory,
    IDomainEventReader? events = null, ITenantMembershipDirectoryReader? memberships = null,
    IEmailAddressDirectoryReader? emails = null, IUserDisplayNameReader? profiles = null,
    IPersonMemberDisplayReader? people = null)
    : IRequestHandler<ListTeamMembers, Page<TeamMemberView>>
{
    public async ValueTask<Result<Page<TeamMemberView>>> HandleAsync(
        IRequestContext<ListTeamMembers> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<TeamMemberView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The team member list limit must be between 1 and 200."));
        Page<TeamMemberView> page;
        try
        {
            page = await directory.ListAsync(
                request.TenantId,
                request.TeamId,
                request.Limit ?? 50,
                request.Cursor,
                ListRequestNormalization.NormalizeSearch(request.Search),
                ListRequestNormalization.IsDescending(request.Sort),
                ct).ConfigureAwait(false);
        }
        catch (AccessControlDirectoryQueryException)
        {
            return Result<Page<TeamMemberView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The team member cursor is invalid."));
        }
        if (page.Items.Any(item => item.TeamId != request.TeamId))
            return Result<Page<TeamMemberView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The team members were not found."));
        if (events is null || memberships is null)
            return Result<Page<TeamMemberView>>.Success(page);
        var enriched = new List<TeamMemberView>(page.Items.Length);
        foreach (var member in page.Items)
        {
            var result = await MemberPresentationEnrichment.WithTeamAsync(events, memberships,
                emails, profiles, people, request.TenantId, member, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
                return Result<Page<TeamMemberView>>.Failure(result.Error);
            enriched.Add(result.Value);
        }
        return Result<Page<TeamMemberView>>.Success(new Page<TeamMemberView>([.. enriched], page.NextCursor));
    }
}
