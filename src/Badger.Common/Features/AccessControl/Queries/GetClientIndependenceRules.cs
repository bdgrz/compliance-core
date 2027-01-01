using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Exports.Commands;
namespace Badger.Features.AccessControl.Queries;

/// <summary>Reads platform draft classifications within a currently authorized client's administration context.</summary>
[Discriminator("bdgrz.independence.client-rules.get", 1)]
public sealed record GetClientIndependenceRules(Uuid TenantId)
    : IReadOnlyRequest, IRequest<IReadOnlyList<IndependenceRuleVersionView>>, IIndependenceAdministrationRequest, ICallable;
