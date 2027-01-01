using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Queries;

[Discriminator("bdgrz.criteria.entries.list", 1)]
public sealed record ListCriteriaCatalogEntries(Uuid TenantId, Uuid EditionId,
    string? Category = null, string? Kind = null, string? ParentIdentifier = null,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<Criterion>>, ITenantAccessRequest, ICallable;
