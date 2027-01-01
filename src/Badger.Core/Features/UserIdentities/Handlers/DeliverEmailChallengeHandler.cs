using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>Delivers a verification challenge; the worker records every attempt as a typed outcome.</summary>
public sealed class DeliverEmailChallengeHandler(EmailChallengeDeliveryWorker worker)
    : IRequestHandler<DeliverEmailChallenge, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<DeliverEmailChallenge> context,
        CancellationToken ct) => worker.DeliverAsync(context.Request, context, ct);
}
