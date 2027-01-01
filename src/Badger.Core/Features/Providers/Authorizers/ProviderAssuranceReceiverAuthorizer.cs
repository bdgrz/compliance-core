using Cntryl.Portia;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Contracts;
namespace Badger.Features.Providers.Authorizers;

/// <summary>Only the trusted process worker may dispatch provider assurance receivers.</summary>
sealed class ProviderAssuranceReceiverAuthorizer : IRequestAuthorizer<IProviderAssuranceReceiver>
{
    public ValueTask<Result> AuthorizeAsync(IRequestContext<IProviderAssuranceReceiver> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the internal provider assurance processes may dispatch their receivers.")));
}
