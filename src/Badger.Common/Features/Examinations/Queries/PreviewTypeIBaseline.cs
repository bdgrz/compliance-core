using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Examinations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Examinations.Queries;

/// <summary>Previews exact Type I sources and unresolved blockers before confirmation.</summary>
[Discriminator("bdgrz.examinations.preview-type-i-baseline", 1)]
public sealed record PreviewTypeIBaseline(Uuid TenantId, Uuid ProgramId, Uuid ExaminationId)
    : IReadOnlyRequest, IRequest<TypeIBaselinePreviewView>, IProgramReadRequest, ICallable;
