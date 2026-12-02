using Cntryl.Portia;
using Cntryl.Fitz.Extensions;
using Bdgrz.Compliance.Features.AdvisorCollaboration.Models;
using Bdgrz.Compliance.Features.Programs.Contracts;
namespace Bdgrz.Compliance.Features.AdvisorCollaboration.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.advisor-collaboration.list-advisor-feedback", 1)]
public sealed record ListAdvisorFeedback(Uuid TenantId, Uuid ProgramId, Uuid HandoffId, int? Limit = null, string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<AdvisorFeedbackView>>, IProgramReadRequest, ICallable;
