using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.client-service.revision.get", 1)]
public sealed record GetClientServiceRevision(Uuid TenantId, Uuid ServiceId, long Revision)
    : IReadOnlyRequest, IRequest<ClientServiceRevisionView>, IClientServiceProgramReadRequest, ICallable;
