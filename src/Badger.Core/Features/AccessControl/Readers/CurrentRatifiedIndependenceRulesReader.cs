using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
namespace Badger.Features.AccessControl.Readers;

sealed class CurrentRatifiedIndependenceRulesReader(IndependenceRuleCatalogReader rules,
    IndependenceRuleRatificationReader ratifications)
{
    public async ValueTask<IndependenceRuleVersionView?> ReadActiveAsync(CancellationToken ct)
    {
        var current = await ratifications.ReadAsync(ct).ConfigureAwait(false);
        if (current.Active is not { } active)
            return null;
        // Ratification was an authorized historical decision. Later staff or duty changes
        // affect new decisions, while the immutable ratified version remains in force.
        var draft = await rules.FindVersionAsync(active.RuleVersion, ct).ConfigureAwait(false);
        if (draft is null)
            return null;
        var projected = IndependenceRuleVersionProjection.ApplyRatification(draft, active);
        return projected.IsRatified ? projected : null;
    }
}
