using Cntryl.Portia;
using Badger.Features.Applications.Readers;
using Badger.Features.Evidence.Models;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.Applications.Services;

sealed class ApplicationEvidenceSourceAccess(EvidenceArtifactReadAccess access)
    : IApplicationEvidenceSourceAccess
{
    public async ValueTask<bool> CanReadAsync(Uuid tenantId, Uuid userId, Uuid artifactId,
        CancellationToken ct = default)
    {
        if (userId == Uuid.Empty)
            return false;
        var result = await access.RequireAsync(tenantId, userId, artifactId, ct)
            .ConfigureAwait(false);
        return result.IsSuccess;
    }
}
