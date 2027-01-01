using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Previews source authority and conflicts; never applies facts or reveals restricted values.</summary>
[Discriminator("bdgrz.workforce.source.preview", 1)]
public sealed record PreviewWorkforceSourceObservation(Uuid TenantId, Uuid ObservationId)
    : IReadOnlyRequest, IRequest<WorkforceSourcePreview>, IWorkforceRequest, ICallable;
