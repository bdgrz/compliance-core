using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Commands;

[Discriminator("bdgrz.criteria.entries.export", 1)]
public sealed record ExportCriteriaCatalogEntries(Uuid TenantId, Uuid EditionId,
    string? Category = null, string? Kind = null, string? ParentIdentifier = null,
    int? Limit = null, string? Cursor = null)
    : IRequest<Page<Criterion>>, ITenantAccessRequest, ICallable, IReadOnlyRequest;
