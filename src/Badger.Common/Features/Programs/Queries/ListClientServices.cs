using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.client-service.list", 1)]
public sealed record ListClientServices(Uuid TenantId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ClientServiceView>>, IProgramManagementRequest, ICallable;
