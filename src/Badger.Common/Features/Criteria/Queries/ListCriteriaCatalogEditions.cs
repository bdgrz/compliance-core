using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Queries;

[Discriminator("bdgrz.criteria.editions.list", 1)]
public sealed record ListCriteriaCatalogEditions(Uuid TenantId)
    : IReadOnlyRequest, IRequest<IReadOnlyList<CriteriaCatalogEdition>>, ITenantAccessRequest, ICallable;
