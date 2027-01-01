using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Projections;

public sealed record IndependenceRuleCatalogReadSnapshot(IndependenceRuleCatalog Owner, IndependenceRuleVersionContent? Content)
{
    public long Sequence => Owner.Sequence;
    public IndependenceRuleVersionView? Current => Content?.Version;
    public IndependenceRuleCatalogRules Rules => IndependenceRuleCatalogRules.FromCurrent(Sequence, Current, Owner.Uses.HasActiveUse);
}
