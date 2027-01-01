using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.system_instance.list", 1)]
public sealed record ListSystemInstances(Uuid TenantId, Uuid ApplicationId,
    int? Limit = null, string? Cursor = null, long? MinimumApplicationRevision = null)
    : IReadOnlyRequest, IRequest<Page<SystemInstanceView>>, IRestrictedApplicationResourceReadRequest, ICallable;
