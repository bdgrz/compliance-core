using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Bdgrz.Compliance.Features.AccessControl.Commands;
using Bdgrz.Compliance.Features.Operations.Models;
using Bdgrz.Compliance.Features.Programs.Contracts;
using Bdgrz.Compliance.Features.Work.Commands;
namespace Bdgrz.Compliance.Features.Operations.Queries;

/// <summary>Lists active controls whose ownership, cadence, or expected work is blocking.</summary>
[Discriminator("bdgrz.control.operating_blockers.list", 1)]
public sealed record ListControlOperatingBlockers(Uuid TenantId, Uuid ProgramId,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlOperatingBlockerView>>, IProgramReadRequest, ICallable;
