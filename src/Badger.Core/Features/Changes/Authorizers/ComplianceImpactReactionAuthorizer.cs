using Cntryl.Portia;
using Badger.Features.Changes.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Incidents.Commands;
namespace Badger.Features.Changes.Authorizers;

sealed class ComplianceImpactReactionAuthorizer : IRequestAuthorizer<IComplianceImpactReactionRequest>
{
    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<IComplianceImpactReactionRequest> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only a trusted reactor may dispatch compliance-impact follow-up.")));
}
