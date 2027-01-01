using Cntryl.Portia;
using Badger.Features.AuditPackages.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPackages.Queries;

/// <summary>Reads the feature state required by the linked product workflow.</summary>
[Discriminator("bdgrz.audit-packages.get-audit-package-manifest", 1)]
public sealed record GetAuditPackageManifest(Uuid TenantId, Uuid ProgramId, Uuid AuditPackageManifestId)
    : IRequest<AuditPackageManifestView>, IProgramReadRequest, ICallable;
