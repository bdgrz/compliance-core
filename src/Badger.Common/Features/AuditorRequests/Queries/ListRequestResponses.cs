using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditorRequests.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.auditor-requests.list-request-responses", 1)]
public sealed record ListRequestResponses(Uuid TenantId, Uuid ProgramId, Uuid AuditorRequestId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AuditorRequestResponseView>>, IProgramReadRequest, ICallable;
