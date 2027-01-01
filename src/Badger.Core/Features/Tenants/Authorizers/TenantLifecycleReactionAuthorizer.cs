using Cntryl.Portia;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Tenants.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Tenants.Authorizers;

/// <summary>Allows tenant lifecycle commands only from Portia's trusted system actor.</summary>
sealed class TenantLifecycleReactionAuthorizer : IRequestAuthorizer<ITenantLifecycleReactionRequest>
{
    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<ITenantLifecycleReactionRequest> context,
        CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only Portia's trusted system actor may dispatch this request.")));
}
