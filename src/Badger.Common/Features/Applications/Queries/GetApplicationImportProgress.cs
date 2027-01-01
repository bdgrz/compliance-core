using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application_import.progress", 1)]
public sealed record GetApplicationImportProgress(Uuid TenantId, Uuid BatchId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ApplicationImportProgress>, IApplicationInventoryRequest, ICallable;
