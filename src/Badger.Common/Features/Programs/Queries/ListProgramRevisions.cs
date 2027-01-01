using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
namespace Badger.Features.Programs.Queries;

[Discriminator("bdgrz.program.revisions.list", 1)]
public sealed record ListProgramRevisions(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null, long? MinimumProgramRevision = null)
    : IReadOnlyRequest, IRequest<Page<ProgramRevisionView>>, IProgramReadRequest, ICallable;
