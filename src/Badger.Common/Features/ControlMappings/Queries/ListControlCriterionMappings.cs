using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.ControlMappings.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.ControlMappings.Queries;

/// <summary>Lists mappings in a program, optionally for one control, edition, or status.</summary>
[Discriminator("bdgrz.control_mappings.list", 1)]
public sealed record ListControlCriterionMappings(Uuid TenantId, Uuid ProgramId,
    Uuid? ControlId = null, Uuid? EditionId = null, string? Status = null,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<ControlCriterionMappingView>>, IProgramReadRequest, ICallable;
