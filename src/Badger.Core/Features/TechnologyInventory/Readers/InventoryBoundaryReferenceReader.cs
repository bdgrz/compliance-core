using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Readers;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.TechnologyInventory.Readers;

/// <summary>
///     Reads the boundary reverse index for one inventory record after confirming the record exists
///     in the tenant and the index has caught up; rows for any other tenant or record hide it.
/// </summary>
static class InventoryBoundaryReferenceReader
{
    public static async ValueTask<Result<Page<ApplicationBoundaryReferenceView>>> ListAsync(
        bool recordExists, string noun, string subjectType, Uuid tenantId, Uuid recordId,
        int? limit, string? cursor, IApplicationBoundaryReferenceDirectory directory,
        ApplicationBoundaryReferenceReadConsistency consistency, CancellationToken ct)
    {
        var notFound = Result<Page<ApplicationBoundaryReferenceView>>.Failure(new RequestError(
            RequestErrorKind.NotFound, $"The {noun} was not found."));
        if (!recordExists)
            return notFound;
        var ready = await consistency.EnsureCaughtUpAsync(tenantId, ct).ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<Page<ApplicationBoundaryReferenceView>>.Failure(ready.Error);
        Page<ApplicationBoundaryReferenceView> page;
        try
        {
            page = await directory.ListAsync(tenantId, subjectType, recordId, limit ?? 50,
                cursor, ct).ConfigureAwait(false);
        }
        catch (KvDirectoryQueryException)
        {
            return Result<Page<ApplicationBoundaryReferenceView>>.Failure(new RequestError(
                RequestErrorKind.Validation, $"The {noun} boundary reference cursor is invalid."));
        }
        return page.Items.Any(item => item.TenantId != tenantId ||
                                      item.SubjectType != subjectType ||
                                      item.GovernedRecordId != recordId)
            ? notFound
            : Result<Page<ApplicationBoundaryReferenceView>>.Success(page);
    }

    public static Result<Page<ApplicationBoundaryReferenceView>>? RejectLimit(int? limit, string noun) =>
        limit is < 1 or > 200
            ? Result<Page<ApplicationBoundaryReferenceView>>.Failure(new RequestError(
                RequestErrorKind.Validation,
                $"The {noun} boundary reference list limit must be between 1 and 200."))
            : default(Result<Page<ApplicationBoundaryReferenceView>>?);
}
