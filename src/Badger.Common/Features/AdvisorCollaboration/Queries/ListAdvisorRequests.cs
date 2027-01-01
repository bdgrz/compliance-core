using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AdvisorCollaboration.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.advisor-collaboration.list-advisor-requests", 1)]
public sealed record ListAdvisorRequests(Uuid TenantId, Uuid ProgramId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AdvisorRequestSummaryView>>, IProgramReadRequest, ICallable;
