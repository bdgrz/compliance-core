using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Operations.Services;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Queries;
namespace Badger.Features.Operations.Handlers;

/// <summary>Returns current scoped period authority after its native opening has applied.</summary>
public sealed class GetObservationPeriodHandler(IAggregateReader reader)
    : IRequestHandler<GetObservationPeriod, ObservationPeriodView>
{
    public ValueTask<Result<ObservationPeriodView>> HandleAsync(IRequestContext<GetObservationPeriod> context, CancellationToken ct)
    {
        var request = context.Request;
        return ObservationPeriodRead.GetAsync(reader, request.TenantId, request.ProgramId, request.ObservationPeriodId, ct);
    }
}
