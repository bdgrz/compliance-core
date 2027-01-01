using Cntryl.Portia;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.client-service.get", 1)]
public sealed record GetClientService(Uuid TenantId, Uuid ServiceId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ClientServiceView>, IClientServiceProgramReadRequest, ICallable;
