using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Contracts;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AuditorRequests.Authorizers;

/// <summary>Only the trusted process worker may dispatch the request resolution and child materialization receivers.</summary>
sealed class AuditorRequestReceiverAuthorizer : IRequestAuthorizer<IAuditorRequestReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IAuditorRequestReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal auditor request processes may dispatch auditor request receivers.")));
}
