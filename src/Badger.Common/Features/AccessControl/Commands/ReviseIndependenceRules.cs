using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Commands;

[Discriminator("bdgrz.independence.rules.revise", 1)]
public sealed record ReviseIndependenceRules(Uuid CommandId, long ExpectedSequence,
    IndependenceRuleContent Content) : IRequest<IndependenceRuleVersionView>,
    IIndependenceRuleAdministrationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
