using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Models;
using Badger.Features.Retention.Readers;
namespace Badger.Features.Retention.Services;

sealed class ArtifactRetentionRead(IAggregateReader reader, IDomainEventReader events, TimeProvider clock)
{
    public async ValueTask<Result<ArtifactRetentionView>> GetAsync(Uuid tenant, string kind, Uuid id,
        long? minimumRevision, CancellationToken ct)
    {
        if (minimumRevision is < 1)
            return Result<ArtifactRetentionView>.Failure(new RequestError(RequestErrorKind.Validation,
                "The minimum retention revision must be positive."));
        var source = await ArtifactRetentionSourceReader.LoadAsync(reader, tenant, kind, id, ct).ConfigureAwait(false);
        if (!source.IsSuccess)
            return Result<ArtifactRetentionView>.Failure(source.Error!);
        var directory = new ArtifactRetentionReader(reader, events);
        var retention = await directory.ReadAsync(source.Value, ct).ConfigureAwait(false);
        if (!retention.IsSuccess)
            return Result<ArtifactRetentionView>.Failure(retention.Error!);
        if (minimumRevision > retention.Value.Revision)
            return Result<ArtifactRetentionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The requested retention composition revision is not yet durable.", true));
        var fence = await ArtifactRetentionSourceReader.CheckAsync(reader, source.Value, ct).ConfigureAwait(false);
        if (!fence.IsSuccess)
            return Result<ArtifactRetentionView>.Failure(fence.Error!);
        var current = await directory.ReadAsync(source.Value, ct).ConfigureAwait(false);
        if (!current.IsSuccess || current.Value.Stamp != retention.Value.Stamp)
            return Result<ArtifactRetentionView>.Failure(new RequestError(RequestErrorKind.Conflict,
                "Retention changed during this request.", true));
        return Result<ArtifactRetentionView>.Success(retention.Value.Assess(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)));
    }
}
