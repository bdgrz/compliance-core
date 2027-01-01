using Cntryl.Portia;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.UserIdentities.Processes;
namespace Badger.Features.MethodologyTemplates.Services;

public sealed class MethodologyTemplateDirectoryReadConsistency(IMethodologyTemplateDirectoryReader directory,
    IDomainEventReader events)
{
    public async ValueTask<Result<ProjectionCheckpoint>> CaptureAsync(CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(ct).ConfigureAwait(false);
        return await HasPendingAsync(checkpoint, ct).ConfigureAwait(false)
            ? Result<ProjectionCheckpoint>.Failure(Behind()) : Result<ProjectionCheckpoint>.Success(checkpoint);
    }

    public async ValueTask<Result> ConfirmAsync(ProjectionCheckpoint fence, CancellationToken ct)
    {
        var checkpoint = await directory.LoadCheckpointAsync(ct).ConfigureAwait(false);
        return checkpoint != fence || await HasPendingAsync(checkpoint, ct).ConfigureAwait(false)
            ? Result.Failure(Behind()) : Result.Success;
    }

    async ValueTask<bool> HasPendingAsync(ProjectionCheckpoint checkpoint, CancellationToken ct)
    {
        await using var pending = events.ReadAsync(CassieMethodologyTemplateDirectory.Pattern, checkpoint.Cursor, ct)
            .GetAsyncEnumerator(ct);
        return await pending.MoveNextAsync().ConfigureAwait(false);
    }
    static RequestError Behind() => new(RequestErrorKind.Conflict,
        "The published methodology directory changed or has not reached its source. Retry the query.", isTransient: true);
}
