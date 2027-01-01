using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Queries;

[Discriminator("bdgrz.criteria.edition.get", 1)]
public sealed record GetCriteriaCatalogEdition(Uuid TenantId, Uuid EditionId)
    : IReadOnlyRequest, IRequest<CriteriaCatalogEdition>, ITenantAccessRequest, ICallable;
