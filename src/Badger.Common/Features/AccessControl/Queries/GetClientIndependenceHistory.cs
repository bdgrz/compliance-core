using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
namespace Badger.Features.AccessControl.Queries;

[Discriminator("bdgrz.independence.history.get", 1)]
public sealed record GetClientIndependenceHistory(Uuid TenantId)
    : IReadOnlyRequest, IRequest<IndependenceHistoryView>, IIndependenceAdministrationRequest, ICallable;
