using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Work.Handlers;

/// <summary>Records only the exact admitted attempt, with original native result recovery before live guard reads.</summary>
public sealed class RecordWorkDigestDeliveryHandler(WeeklyDigestOperations operations) : IRequestHandler<RecordWorkDigestDelivery>
{
    public ValueTask<Result> HandleAsync(IRequestContext<RecordWorkDigestDelivery> context, CancellationToken ct) =>
        WorkDigestSourceFailures.ClassifyAsync(() => operations.RecordAsync(context, ct));
}
