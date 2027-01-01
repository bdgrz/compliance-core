using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Applications.Events;
using Badger.Features.Applications.Readers;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Applications.Models;

sealed class ApplicationImportVisibilityReadConsistency(IApplicationDirectoryReader directory,
    IDomainEventReader events)
{
    public async ValueTask<Result<ProjectionCheckpoint>> CaptureAsync(Uuid tenantId, CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(tenantId, ct).ConfigureAwait(false);
        return await HasPendingCommitAsync(tenantId, checkpoint, ct).ConfigureAwait(false)
            ? Result<ProjectionCheckpoint>.Failure(BehindSource())
            : Result<ProjectionCheckpoint>.Success(checkpoint);
    }

    public async ValueTask<Result> ConfirmAsync(Uuid tenantId, ProjectionCheckpoint fence, CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(tenantId, ct).ConfigureAwait(false);
        return checkpoint != fence || await HasPendingCommitAsync(tenantId, fence, ct).ConfigureAwait(false)
            ? Result.Failure(BehindSource()) : Result.Success;
    }

    async ValueTask<bool> HasPendingCommitAsync(Uuid tenantId, ProjectionCheckpoint checkpoint, CancellationToken ct)
    {
        var count = 0;
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString()),
                           checkpoint.Cursor, ct).ConfigureAwait(false))
            if (count++ == ApplicationDirectoryBacklog.ScanLimit || record.Event is ApplicationImportCommitted)
                return true;
        return false;
    }

    static RequestError BehindSource() => new(RequestErrorKind.Conflict,
        "Application import visibility is changing or has not finished projecting. Retry the read.", isTransient: true);
}
