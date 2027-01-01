using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Authorizers;

/// <summary>Delivery outcomes are recorded by the trusted process principal only; no actor decides what the relay did.</summary>
public sealed class EmailChallengeDeliveryOutcomeAuthorizer : IRequestAuthorizer<IEmailChallengeDeliveryOutcome>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IEmailChallengeDeliveryOutcome> context,
        CancellationToken ct) => ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "Only the email challenge delivery process may record delivery outcomes.")));
}
