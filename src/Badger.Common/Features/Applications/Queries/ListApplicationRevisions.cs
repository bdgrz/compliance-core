using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application.revision.list", 1)]
public sealed record ListApplicationRevisions(Uuid TenantId, Uuid ApplicationId,
    int? Limit = null, string? Cursor = null, long? MinimumApplicationRevision = null)
    : IReadOnlyRequest, IRequest<Page<ApplicationRevisionView>>, IRestrictedApplicationResourceReadRequest, ICallable;
