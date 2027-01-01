using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>Delivers an identity recovery challenge; the worker records every attempt as a typed outcome.</summary>
public sealed class DeliverRecoveryChallengeHandler(EmailChallengeDeliveryWorker worker)
    : IRequestHandler<DeliverRecoveryChallenge, ReceiverOutcome>
{
    public ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<DeliverRecoveryChallenge> context,
        CancellationToken ct) => worker.DeliverAsync(context.Request, context, ct);
}
