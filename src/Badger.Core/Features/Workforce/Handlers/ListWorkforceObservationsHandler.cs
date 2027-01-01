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
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Workforce.Services;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Queries;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Handlers;

public sealed class ListWorkforceObservationsHandler(IWorkforceObservationDirectoryReader directory,
    WorkforceObservationReadConsistency consistency, WorkforceObservationResolutions resolutions)
    : IRequestHandler<ListWorkforceObservations, Page<WorkforceObservationView>>
{
    static readonly string[] Kinds = ["joiner", "mover", "leaver"];

    public async ValueTask<Result<Page<WorkforceObservationView>>> HandleAsync(
        IRequestContext<ListWorkforceObservations> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > 200)
            return Invalid("The workforce observation list limit must be between 1 and 200.");
        if (request.Kind is { } kind && !Kinds.Contains(kind))
            return Invalid("The observation kind must be joiner, mover, or leaver.");
        var ready = await consistency.EnsureCaughtUpAsync(request.TenantId, ct)
            .ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<Page<WorkforceObservationView>>.Failure(ready.Error);
        Page<WorkforceObservationView> page;
        try
        {
            page = await directory.ListAsync(request.TenantId, request.Kind, request.Limit ?? 50,
                request.Cursor, ct).ConfigureAwait(false);
        }
        catch (WorkforceDirectoryQueryException)
        {
            return Invalid("The workforce observation cursor is invalid.");
        }
        if (page.Items.Any(item => item.TenantId != request.TenantId))
            return Result<Page<WorkforceObservationView>>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The workforce observations were not found."));
        var closures = await resolutions.LoadAsync(request.TenantId,
            [.. page.Items.Select(static item => item.ObservationId)], ct).ConfigureAwait(false);
        if (!closures.IsSuccess)
            return Result<Page<WorkforceObservationView>>.Failure(closures.Error);
        return Result<Page<WorkforceObservationView>>.Success(new Page<WorkforceObservationView>([.. page.Items.Select(item =>
            {
                var closure = closures.Value.GetValueOrDefault(item.ObservationId);
                return item with { Status = WorkforceObservationStatus.Of(closure), Resolution = closure };
            }).ToArray()], page.NextCursor));
    }

    static Result<Page<WorkforceObservationView>> Invalid(string message) =>
        Result<Page<WorkforceObservationView>>.Failure(
            new RequestError(RequestErrorKind.Validation, message));
}
