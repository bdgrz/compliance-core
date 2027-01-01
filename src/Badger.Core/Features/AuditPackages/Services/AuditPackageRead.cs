using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AuditPackages.Services;

static class AuditPackageRead
{
    public static async ValueTask<Result<AuditPackageView>> GetAsync(AuditPackageReader reader, Uuid tenantId,
        Uuid programId, Uuid packageId, CancellationToken ct)
    {
        try
        {
            var package = await reader.ReadAsync(tenantId, programId, packageId, ct).ConfigureAwait(false);
            return package.View is { } view && view.TenantId == tenantId && view.ProgramId == programId &&
                   view.AuditPackageId == packageId
                ? Result<AuditPackageView>.Success(view)
                : Result<AuditPackageView>.Failure(new RequestError(RequestErrorKind.NotFound,
                    "The audit package was not found in this program."));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<AuditPackageView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The audit package's immutable content cannot be verified.",
                isTransient: exception is ImmutableContentUnavailableException));
        }
    }
}
