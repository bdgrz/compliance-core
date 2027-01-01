using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application_import.omission.preview", 1)]
public sealed record PreviewApplicationImportOmissionProposal(Uuid TenantId, Uuid BatchId)
    : IReadOnlyRequest, IRequest<ApplicationImportOmissionPreview>, IApplicationInventoryRequest, ICallable;
