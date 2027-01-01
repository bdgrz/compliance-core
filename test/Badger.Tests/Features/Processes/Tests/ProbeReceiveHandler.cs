using Cntryl.Portia;
using Badger.Tests.Features.SourceFacts.Tests;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
namespace Badger.Tests.Features.Processes.Tests;

sealed class ProbeReceiveHandler(ProbeReceiveRecorder recorder) : IRequestHandler<ProbeReceive, ReceiverOutcome>,
    IRequestAuthorizer<ProbeReceive>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ProbeReceive> context, CancellationToken ct) =>
        ValueTask.FromResult(recorder.Handle(context.Request));

    public ValueTask<Result> AuthorizeAsync(IRequestContext<ProbeReceive> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden, "System only.")));
}
