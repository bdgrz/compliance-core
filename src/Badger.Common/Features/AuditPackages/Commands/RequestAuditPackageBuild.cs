using Cntryl.Portia;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AuditPackages.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.AuditPackages.Commands;

/// <summary>Authored package intent whose exact first-owner acceptance is replayed on every identical retry.</summary>
[Discriminator("bdgrz.audit-packages.request-audit-package-build", 2)]
public sealed record RequestAuditPackageBuild(Uuid TenantId, Uuid ProgramId, Uuid ExaminationId, Uuid PackageId, string PackageKind, string BuildKey, long ExpectedManifestRevision, long PackageVersion)
    : IRequest<OperationAcceptedResponse>, IProgramScopedRequest, IClientManagementMutationRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => AuditPackageCommandIdentity.Build(PackageId, PackageVersion, BuildKey);
}
