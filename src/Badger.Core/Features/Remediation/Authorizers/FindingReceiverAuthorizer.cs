using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Contracts;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Remediation.Authorizers;

/// <summary>Only the trusted process worker may dispatch finding closure and child materialization receivers.</summary>
sealed class FindingReceiverAuthorizer : IRequestAuthorizer<IFindingReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IFindingReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal finding processes may dispatch finding receivers.")));
}
