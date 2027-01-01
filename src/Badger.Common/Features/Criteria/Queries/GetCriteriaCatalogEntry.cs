using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Queries;

[Discriminator("bdgrz.criteria.entry.get", 1)]
public sealed record GetCriteriaCatalogEntry(Uuid TenantId, Uuid EditionId,
    string Identifier) : IReadOnlyRequest, IRequest<Criterion>, ITenantAccessRequest, ICallable;
