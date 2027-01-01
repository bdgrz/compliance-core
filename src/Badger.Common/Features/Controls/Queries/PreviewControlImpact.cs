using Cntryl.Portia;
using Badger.Features.Controls.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Controls.Queries;

/// <summary>Previews the pending successor or retirement at one exact control revision.</summary>
[Discriminator("bdgrz.control.impact.preview", 1)]
public sealed record PreviewControlImpact(Uuid TenantId, Uuid ProgramId, Uuid ControlId,
    long ExpectedRevision)
    : IReadOnlyRequest, IRequest<ControlImpactPreview>, IProgramScopedRequest, ICallable;
