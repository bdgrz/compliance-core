using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Exports.Commands;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.client-service.revisions.list", 1)]
public sealed record ListClientServiceRevisions(Uuid TenantId, Uuid ServiceId,
    int? Limit = null, string? Cursor = null, long? MinimumServiceRevision = null)
    : IReadOnlyRequest, IRequest<Page<ClientServiceRevisionView>>, IClientServiceProgramReadRequest, ICallable;
