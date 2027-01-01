using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Contracts;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Readiness.Authorizers;

/// <summary>Only the trusted process worker may dispatch readiness run and readiness decision receivers.</summary>
sealed class ReadinessReceiverAuthorizer : IRequestAuthorizer<IReadinessReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IReadinessReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal readiness processes may dispatch readiness receivers.")));
}
