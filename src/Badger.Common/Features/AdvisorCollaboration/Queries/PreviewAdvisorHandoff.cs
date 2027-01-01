using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AdvisorCollaboration.Queries;

/// <summary>Previews the exact selected source content in an unshared advisor handoff.</summary>
[Discriminator("bdgrz.advisor-collaboration.preview-advisor-handoff", 1)]
public sealed record PreviewAdvisorHandoff(Uuid TenantId, Uuid ProgramId, Uuid HandoffId)
    : IReadOnlyRequest, IRequest<AdvisorHandoffPreviewView>, IProgramScopedRequest, ICallable;
