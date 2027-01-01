using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.Readiness.Models;
namespace Badger.Features.Readiness.Queries;

/// <summary>Lists the program's Type I entry decisions, newest first.</summary>
[Discriminator("bdgrz.readiness.type_i_entry.list", 1)]
public sealed record ListTypeIEntryDecisions(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<TypeIEntryDecisionView>>, IProgramReadRequest, ICallable;
