using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.independence.rules.ratify", 1)]
public sealed record RatifyIndependenceRuleVersion(Uuid CommandId, Uuid RatificationId, long RuleVersion,
    long ExpectedRuleCatalogSequence, long ExpectedRatificationSequence, string ExpectedContentDigest,
    string SourceReference, long ExpectedRevision) : IRequest<IndependenceRuleRatificationView>, IPersonalRuleRatificationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
