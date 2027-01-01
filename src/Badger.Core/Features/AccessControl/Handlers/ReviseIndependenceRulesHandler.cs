using Cntryl.Portia;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Handlers;

public sealed class ReviseIndependenceRulesHandler(IndependenceRuleCatalogOperations operations)
    : IRequestHandler<ReviseIndependenceRules, IndependenceRuleVersionView>
{
    public ValueTask<Result<IndependenceRuleVersionView>> HandleAsync(IRequestContext<ReviseIndependenceRules> context,
        CancellationToken ct) => operations.ReviseAsync(context, ct);
}
