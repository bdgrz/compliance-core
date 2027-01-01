using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.auditor-requests.list-auditor-requests", 1)]
public sealed record ListAuditorRequests(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AuditorRequestSummaryView>>, IProgramReadRequest, ICallable;
