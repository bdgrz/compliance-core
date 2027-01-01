using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application_import.get", 1)]
public sealed record GetApplicationImport(Uuid TenantId, Uuid BatchId,
    long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ApplicationImportView>, IApplicationInventoryRequest, ICallable;
