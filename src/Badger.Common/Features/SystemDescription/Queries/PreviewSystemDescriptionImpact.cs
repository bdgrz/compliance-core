using Cntryl.Portia;
using Badger.Features.Programs.Contracts;
using Badger.Features.SystemDescription.Models;
namespace Badger.Features.SystemDescription.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.system-description.preview-system-description-impact", 1)]
public sealed record PreviewSystemDescriptionImpact(Uuid TenantId, Uuid ProgramId, Uuid SystemDescriptionId)
    : IReadOnlyRequest, IRequest<SystemDescriptionImpactPreview>, IProgramReadRequest, ICallable;
