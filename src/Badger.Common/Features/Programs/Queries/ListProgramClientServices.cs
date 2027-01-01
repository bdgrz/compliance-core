using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.client-service.program.list", 1)]
public sealed record ListProgramClientServices(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ClientServiceView>>, IProgramReadRequest, ICallable;
