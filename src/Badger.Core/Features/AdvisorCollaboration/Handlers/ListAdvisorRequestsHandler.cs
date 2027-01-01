using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.AdvisorCollaboration.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.AdvisorCollaboration.Queries;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AdvisorCollaboration.Handlers;

public sealed class ListAdvisorRequestsHandler(IAdvisorHandoffDirectoryReader directory,
    AdvisorHandoffListReadConsistency consistency, IAdvisorHandoffListAccess listAccess,
    TimeProvider clock)
    : IRequestHandler<ListAdvisorRequests, Page<AdvisorRequestSummaryView>>
{
    const int DefaultLimit = 50;

    public async ValueTask<Result<Page<AdvisorRequestSummaryView>>> HandleAsync(
        IRequestContext<ListAdvisorRequests> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.Limit is < 1 or > 200)
            return Invalid();

        if (!UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var userId))
            return Result<Page<AdvisorRequestSummaryView>>.Failure(new RequestError(
                RequestErrorKind.Unauthorized,
                "Listing advisor handoffs requires a Bdgrz user identity."));
        var visibility = await listAccess.GetListVisibilityAsync(request.TenantId,
            request.ProgramId, userId, ct).ConfigureAwait(false);
        if (visibility == AdvisorHandoffListVisibility.Denied)
            return Denied();

        var fence = await consistency.CaptureAsync(request.TenantId, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<Page<AdvisorRequestSummaryView>>.Failure(fence.Error);

        Page<AdvisorRequestSummaryView> page;
        try
        {
            page = visibility == AdvisorHandoffListVisibility.SharedOnly
                ? await directory.ListSharedProgramAsync(request.TenantId, request.ProgramId,
                    DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime),
                    request.Limit ?? DefaultLimit, request.Cursor, ct).ConfigureAwait(false)
                : await directory.ListProgramAsync(request.TenantId, request.ProgramId,
                    request.Limit ?? DefaultLimit, request.Cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<AdvisorRequestSummaryView>>.Failure(new RequestError(
                RequestErrorKind.Validation, "The advisor handoff cursor is invalid."));
        }

        if (page.Items.Any(item => item.TenantId != request.TenantId ||
                                   item.ProgramId != request.ProgramId))
            return Result<Page<AdvisorRequestSummaryView>>.Failure(new RequestError(
                RequestErrorKind.Conflict,
                "The advisor handoff projection has an invalid program scope."));

        var confirmed = await consistency.ConfirmUnchangedAndCaughtUpAsync(request.TenantId,
            fence.Value, ct).ConfigureAwait(false);
        if (!confirmed.IsSuccess)
            return Result<Page<AdvisorRequestSummaryView>>.Failure(confirmed.Error);

        var currentVisibility = await listAccess.GetListVisibilityAsync(request.TenantId,
            request.ProgramId, userId, ct).ConfigureAwait(false);
        if (currentVisibility == AdvisorHandoffListVisibility.Denied)
            return Denied();
        return currentVisibility == visibility
            ? Result<Page<AdvisorRequestSummaryView>>.Success(page)
            : Result<Page<AdvisorRequestSummaryView>>.Failure(new RequestError(
                RequestErrorKind.Conflict,
                "Advisor handoff list access changed during the read. Retry the query.",
                isTransient: true));
    }

    static Result<Page<AdvisorRequestSummaryView>> Invalid() =>
        Result<Page<AdvisorRequestSummaryView>>.Failure(new RequestError(RequestErrorKind.Validation,
            "Advisor handoff lists require tenant and program identities and a limit between 1 and 200."));

    static Result<Page<AdvisorRequestSummaryView>> Denied() =>
        Result<Page<AdvisorRequestSummaryView>>.Failure(new RequestError(RequestErrorKind.Forbidden,
            "The actor may not list advisor handoffs in this program."));
}
