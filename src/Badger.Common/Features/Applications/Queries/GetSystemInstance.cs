using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.system_instance.get", 1)]
public sealed record GetSystemInstance(Uuid TenantId, Uuid ApplicationId, Uuid SystemInstanceId,
    long? MinimumApplicationRevision = null, long? MinimumInstanceRevision = null)
    : IReadOnlyRequest, IRequest<SystemInstanceView>, IRestrictedApplicationResourceReadRequest, ICallable;
