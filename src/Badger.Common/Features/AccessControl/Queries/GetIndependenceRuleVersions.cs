using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.independence.rules.list", 1)]
public sealed record GetIndependenceRuleVersions : IReadOnlyRequest, IRequest<IReadOnlyList<IndependenceRuleVersionView>>,
    IIndependenceRuleAdministrationRequest, ICallable;
