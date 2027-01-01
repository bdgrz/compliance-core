using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Services;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AccessControl.Readers;
namespace Badger.Features.AccessControl.Handlers;

public sealed class GetClientIndependenceRulesHandler(IndependenceRuleCatalogReader rules, IndependenceRuleRatificationReader ratifications)
    : IRequestHandler<GetClientIndependenceRules, IReadOnlyList<IndependenceRuleVersionView>>
{
    public async ValueTask<Result<IReadOnlyList<IndependenceRuleVersionView>>> HandleAsync(
        IRequestContext<GetClientIndependenceRules> context, CancellationToken ct)
    {
        try
        {
            var versions = await rules.ReadVersionsAsync(ct).ConfigureAwait(false);
            var decisions = await ratifications.ReadHistoryAsync(ct).ConfigureAwait(false);
            return Result<IReadOnlyList<IndependenceRuleVersionView>>.Success(
                IndependenceRuleVersionProjection.ApplyRatifications(versions, decisions));
        }
        catch (Badger.Features.Content.Services.ImmutableContentIntegrityException error)
        {
            return Result<IReadOnlyList<IndependenceRuleVersionView>>.Failure(IndependenceCatalogContent.Failure(error));
        }
    }
}
