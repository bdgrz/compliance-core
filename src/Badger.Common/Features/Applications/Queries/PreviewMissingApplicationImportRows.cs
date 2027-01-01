using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application_import.missing.preview", 1)]
public sealed record PreviewMissingApplicationImportRows(Uuid TenantId, Uuid BatchId,
    int? Limit = null, string? Cursor = null, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<Page<ApplicationImportMissingRow>>, IApplicationInventoryRequest, ICallable;
