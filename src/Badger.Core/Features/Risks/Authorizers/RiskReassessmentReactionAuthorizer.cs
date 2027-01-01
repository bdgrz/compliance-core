using Cntryl.Portia;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Risks.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Risks.Authorizers;

/// <summary>Allows reassessment trigger commands only from Portia's trusted system actor.</summary>
sealed class RiskReassessmentReactionAuthorizer
    : IRequestAuthorizer<IRiskReassessmentReactionRequest>
{
    public ValueTask<Result> AuthorizeAsync(
        IRequestContext<IRiskReassessmentReactionRequest> context, CancellationToken ct) =>
        ValueTask.FromResult(RequestActor.IsSystem(context.Actor)
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only Portia's trusted system actor may dispatch this request.")));
}
