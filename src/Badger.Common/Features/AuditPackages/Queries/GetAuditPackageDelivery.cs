using Cntryl.Portia;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPackages.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-packages.get-audit-package-delivery", 1)]
public sealed record GetAuditPackageDelivery(Uuid TenantId, Uuid ProgramId, Uuid AuditPackageDeliveryId)
    : IRequest<AuditPackageDeliveryView>, IProgramReadRequest, ICallable;
