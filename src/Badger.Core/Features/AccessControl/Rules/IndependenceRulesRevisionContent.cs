using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Rules;

public sealed record IndependenceRulesRevisionContent(Uuid RequestId, long ExpectedSequence, IndependenceRuleVersionView Version);
