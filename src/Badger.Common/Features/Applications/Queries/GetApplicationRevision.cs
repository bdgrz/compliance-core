using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
using Badger.Features.Evidence.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application.revision.get", 1)]
public sealed record GetApplicationRevision(Uuid TenantId, Uuid ApplicationId, long Revision)
    : IReadOnlyRequest, IRequest<ApplicationRevisionView>, IRestrictedApplicationResourceReadRequest, ICallable;
