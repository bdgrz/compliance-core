using Cntryl.Portia;
using Badger.Features.Work.Processes;
using Badger.Features.Work.Services;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Handlers;

/// <summary>Existing trusted delivery receiver; selected native retry precedes mutable source/recipient preparation.</summary>
public sealed class DeliverWeeklyWorkDigestHandler(WeeklyDigestOperations operations) : IRequestHandler<DeliverWeeklyWorkDigest>
{
    public ValueTask<Result> HandleAsync(IRequestContext<DeliverWeeklyWorkDigest> context, CancellationToken ct) =>
        WorkDigestSourceFailures.ClassifyAsync(() => operations.DeliverAsync(context, ct));
}
