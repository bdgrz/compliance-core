using Cntryl.Portia;
using Badger.Features.AuditPackages.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Queries;
using Badger.Features.AuditPackages.Readers;
namespace Badger.Features.AuditPackages.Handlers;

public sealed class GetAuditPackageHandler(AuditPackageReader packages) : IRequestHandler<GetAuditPackage, AuditPackageView>
{
    public ValueTask<Result<AuditPackageView>> HandleAsync(IRequestContext<GetAuditPackage> context, CancellationToken ct)
    {
        var request = context.Request;
        return AuditPackageRead.GetAsync(packages, request.TenantId, request.ProgramId, request.AuditPackageId, ct);
    }
}
