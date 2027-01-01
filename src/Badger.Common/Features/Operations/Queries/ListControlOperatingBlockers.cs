using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Operations.Models;
using Badger.Features.Programs.Contracts;
using Badger.Features.Work.Commands;
namespace Badger.Features.Operations.Queries;

/// <summary>Lists active controls whose ownership, cadence, or expected work is blocking.</summary>
[Discriminator("bdgrz.control.operating_blockers.list", 1)]
public sealed record ListControlOperatingBlockers(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlOperatingBlockerView>>, IProgramReadRequest, ICallable;
