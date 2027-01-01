using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application.get", 1)]
public sealed record GetApplication(Uuid TenantId, Uuid ApplicationId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ApplicationView>, IRestrictedApplicationResourceReadRequest, ICallable;
