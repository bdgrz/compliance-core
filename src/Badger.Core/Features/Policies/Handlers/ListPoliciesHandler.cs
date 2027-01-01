using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Policies.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Policies.Models;
using Badger.Features.Policies.Queries;
using Badger.Features.Policies.Readers;
namespace Badger.Features.Policies.Handlers;

/// <summary>
///     Lists a program's policies from the projection after proving it reached the source, and
///     flags any whose periodic review is overdue today.
/// </summary>
public sealed class ListPoliciesHandler(IPolicyDirectoryReader directory,
    PolicyDirectoryReadConsistency consistency, TimeProvider clock)
    : IRequestHandler<ListPolicies, Page<PolicySummaryView>>
{
    public async ValueTask<Result<Page<PolicySummaryView>>> HandleAsync(
        IRequestContext<ListPolicies> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Result<Page<PolicySummaryView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "Limit must be between 1 and 200."));
        var capture = await consistency.CaptureAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!capture.IsSuccess)
            return Result<Page<PolicySummaryView>>.Failure(capture.Error);
        Page<PolicySummaryView> page;
        try
        {
            page = await directory.ListProgramAsync(request.TenantId, request.ProgramId,
                request.Limit ?? 50, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<PolicySummaryView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The policy cursor is invalid."));
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<Page<PolicySummaryView>>.Failure(PolicyReadFailure.Of(error));
        }
        if (page.Items.Any(item => item.TenantId != request.TenantId ||
                                   item.ProgramId != request.ProgramId))
            return Result<Page<PolicySummaryView>>.Failure(new RequestError(
                RequestErrorKind.Conflict, "The policy projection has an invalid program scope."));
        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId,
            capture.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<Page<PolicySummaryView>>.Failure(confirmed.Error);
        var today = PolicySource.Today(clock);
        return Result<Page<PolicySummaryView>>.Success(new Page<PolicySummaryView>([.. page.Items.Select(item => item with
            {
                ReviewOverdue = item.NextReviewDueOn is { } due && today > due,
            }).ToArray()], page.NextCursor));
    }
}
