using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
using Cntryl.Portia;

namespace Badger.Features.Readiness.Queries;

[Discriminator("bdgrz.readiness.type_i_entry.list", 2)]
public sealed record ListTypeIEntryDecisionsV2(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IRequest<Page<TypeIEntryDecisionRecord>>, IProgramReadRequest, ICallable;
