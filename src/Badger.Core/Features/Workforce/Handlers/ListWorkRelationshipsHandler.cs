using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Workforce.Services;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Handlers;

public sealed class ListWorkRelationshipsHandler(IWorkRelationshipDirectoryReader directory,
    WorkRelationshipReadConsistency consistency, WorkRelationshipSponsorship sponsorship)
    : IRequestHandler<ListWorkRelationships, Page<WorkRelationshipView>>
{
    public async ValueTask<Result<Page<WorkRelationshipView>>> HandleAsync(
        IRequestContext<ListWorkRelationships> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<WorkRelationshipView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The work relationship list limit must be between 1 and 200."));
        var ready = await consistency.EnsureListCaughtUpAsync(request.TenantId, ct)
            .ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<Page<WorkRelationshipView>>.Failure(ready.Error);
        Page<WorkRelationshipView> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false);
        }
        catch (WorkforceDirectoryQueryException)
        {
            return Result<Page<WorkRelationshipView>>.Failure(new RequestError(RequestErrorKind.Validation,
                "The work relationship cursor is invalid."));
        }
        if (page.Items.Any(item => item.TenantId != request.TenantId))
            return Result<Page<WorkRelationshipView>>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The work relationships were not found."));
        var evaluated = await sponsorship.EvaluateAsync(request.TenantId, page.Items, ct).ConfigureAwait(false);
        return evaluated.IsSuccess
            ? Result<Page<WorkRelationshipView>>.Success(Redact(new Page<WorkRelationshipView>([.. evaluated.Value], page.NextCursor)))
            : Result<Page<WorkRelationshipView>>.Failure(evaluated.Error);
    }

    // Lists never disclose restricted workforce fields (M0-D06).
    static Page<WorkRelationshipView> Redact(Page<WorkRelationshipView> page) =>
        new([.. page.Items.Select(static item => item with
        {
            ManagerPersonId = null,
            EmploymentStatusReason = null,
            RestrictedFieldsRedacted = true,
        })], page.NextCursor);
}
