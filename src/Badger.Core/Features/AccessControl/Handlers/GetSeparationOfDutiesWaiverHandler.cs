using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Queries;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetSeparationOfDutiesWaiverHandler(IAggregateReader reader, TimeProvider clock)
    : IRequestHandler<GetSeparationOfDutiesWaiver, SeparationOfDutiesWaiverView>
{
    public async ValueTask<Result<SeparationOfDutiesWaiverView>> HandleAsync(
        IRequestContext<GetSeparationOfDutiesWaiver> context, CancellationToken ct)
    {
        var request = context.Request;
        var waiver = await reader.HydrateAsync(new SeparationOfDutiesWaiver(request.TenantId,
            request.WaiverId), ct).ConfigureAwait(false);
        return waiver.ViewOrNull(clock.GetUtcNow()) is { } view
            ? Result<SeparationOfDutiesWaiverView>.Success(view)
            : Result<SeparationOfDutiesWaiverView>.Failure(new RequestError(
                RequestErrorKind.NotFound, "The separation-of-duties waiver was not found."));
    }
}
