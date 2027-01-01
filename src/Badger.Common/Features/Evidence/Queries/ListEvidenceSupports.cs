using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;

namespace Badger.Features.Evidence.Queries;

/// <summary>Lists active and withdrawn support by default; status may select active or withdrawn.</summary>
[Discriminator("bdgrz.evidence.supports.list", 1)]
public sealed record ListEvidenceSupports(Uuid TenantId, Uuid ProgramId, string? Status = null,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<EvidenceSupportStatusView>>, IProgramReadRequest, ICallable;
