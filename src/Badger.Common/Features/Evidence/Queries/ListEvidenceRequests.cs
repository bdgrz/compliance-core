using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Evidence.Queries;

/// <summary>Lists the program's evidence requests in the order opened; status filters open, fulfilled, or cancelled.</summary>
[Discriminator("bdgrz.evidence.requests.list", 1)]
public sealed record ListEvidenceRequests(Uuid TenantId, Uuid ProgramId, string? Status = null,
    int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<EvidenceRequestView>>, IProgramReadRequest, ICallable;
