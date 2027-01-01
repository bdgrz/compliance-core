using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.UserIdentities.Authorizers;

/// <summary>The receivers of the email challenge delivery process run as the trusted process principal only.</summary>
public sealed class EmailChallengeDeliveryReceiverAuthorizer : IRequestAuthorizer<IEmailChallengeDeliveryReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IEmailChallengeDeliveryReceiver> context,
        CancellationToken ct) => ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
            "Email challenge delivery receivers run only as the system process.")));
}
