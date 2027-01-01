using Cntryl.Portia;
using Badger.Features.Applications.Contracts;
using Badger.Features.Applications.Models;
namespace Badger.Features.Applications.Queries;

[Discriminator("bdgrz.application_import.rejected_report", 1)]
public sealed record GetApplicationImportRejectedReport(Uuid TenantId, Uuid BatchId, long? MinimumRevision = null)
    : IReadOnlyRequest, IRequest<ApplicationImportRejectedReport>, IApplicationInventoryRequest, ICallable;
