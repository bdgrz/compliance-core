using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.AccessControl.Projections;

public sealed record IndependenceRuleRatificationReadSnapshot(IndependenceRuleRatificationCatalog Owner, IndependenceRatificationContent? Content)
{
    public long Sequence => Owner.Sequence;
    public IndependenceRuleRatificationView? Active => Content?.Ratification;
    public IndependenceRuleRatificationRules Rules => IndependenceRuleRatificationRules.FromActive(Sequence, Active, Owner.Uses.HasActiveUse);
}
