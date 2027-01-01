using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessReviews.Services;

static class AccessReviewOutcome
{
    /// <summary>Commits the aggregate's raised events only when the command succeeded.</summary>
    public static AggregateOutcome<T> From<T>(Result<T> result) =>
        result.IsSuccess ? AggregateOutcome.Commit(result) : AggregateOutcome.Discard(result);

    public static Result<T> Failure<T>(RequestErrorKind kind, string message,
        bool transient = false) =>
        Result<T>.Failure(new RequestError(kind, message, isTransient: transient));

    /// <summary>True when the projection checkpoint has reached every event in the tenant area.</summary>
    public static async ValueTask<bool> IsCaughtUpAsync(IDomainEventReader events,
        EventStreamPattern pattern, ProjectionCheckpoint checkpoint, CancellationToken ct)
    {
        await using var pending = events.ReadAsync(pattern, checkpoint.Cursor, ct)
            .GetAsyncEnumerator(ct);
        return !await pending.MoveNextAsync().ConfigureAwait(false);
    }
}
