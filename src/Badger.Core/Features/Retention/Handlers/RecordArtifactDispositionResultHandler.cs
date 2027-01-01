using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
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
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Aggregates;
using Badger.Features.Retention.Authorizers;
using Badger.Features.Retention.Commands;
using Badger.Features.Retention.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Retention.Handlers;

public sealed class RecordArtifactDispositionResultHandler(IAggregateExecutor executor,
    IDomainEventReader events)
    : IRequestHandler<RecordArtifactDispositionResult>
{
    public async ValueTask<Result> HandleAsync(
        IRequestContext<RecordArtifactDispositionResult> context, CancellationToken ct)
    {
        if (!RecordArtifactDispositionResultAuthorizer.IsNamedWorker(context))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "Only the named artifact disposition worker may record storage results."));

        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.DispositionId == Uuid.Empty ||
            request.ArtifactId == Uuid.Empty || request.ExpectedRevision <= 0 ||
            request.AttemptNumber <= 0 || request.ExecutionRequestEventId == Uuid.Empty ||
            request.CompletedAt == default)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An artifact disposition result requires its exact execution attempt and completion time."));
        if (context.CausationId != request.ExecutionRequestEventId)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The result must be caused by the exact artifact disposition execution request."));
        if (!await IsExactExecutionRequestAsync(request, ct).ConfigureAwait(false))
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The execution request event does not match this exact artifact disposition attempt."));

        var actor = ActorReference.ForSystemProcess(
            RecordArtifactDispositionResultAuthorizer.ProcessId, "Artifact disposition worker");
        return await executor.ExecuteAsync(new ArtifactDisposition(request.TenantId,
                request.DispositionId), disposition =>
            {
                var current = disposition.Current;
                if (current is null || current.ArtifactId != request.ArtifactId)
                    return AggregateOutcome.Discard(Result.Failure(new RequestError(
                        RequestErrorKind.NotFound, "The artifact disposition was not found.")));
                if (current.Attempts.Count == 0 ||
                    current.Attempts[^1].Number != request.AttemptNumber)
                    return AggregateOutcome.Discard(Result.Failure(new RequestError(
                        RequestErrorKind.Conflict,
                        "The execution result belongs to an earlier disposition attempt.")));

                return AggregateOutcome.CommitOnSuccess(disposition.RecordExecutionResult(
                    request.ExpectedRevision, request.Outcome, request.FailureCode, actor,
                    request.CompletedAt));
            }, context, ct).ConfigureAwait(false);
    }

    async ValueTask<bool> IsExactExecutionRequestAsync(RecordArtifactDispositionResult request,
        CancellationToken ct)
    {
        var stream = new ArtifactDisposition(request.TenantId, request.DispositionId).Stream;
        await foreach (var record in events.ReadAsync(stream, 0, ct).WithCancellation(ct)
                           .ConfigureAwait(false))
        {
            if (record.Event.Metadata.EventId != request.ExecutionRequestEventId)
                continue;
            return record.Stream == stream &&
                record.Event is ArtifactDispositionExecutionRequested execution &&
                execution.TenantId == request.TenantId &&
                execution.SubjectId == request.DispositionId &&
                execution.Revision == request.ExpectedRevision &&
                execution.State is { } state && state.TenantId == request.TenantId &&
                state.DispositionId == request.DispositionId && state.ArtifactId == request.ArtifactId &&
                state.Attempts is { Count: > 0 } &&
                state.Attempts[^1].Number == request.AttemptNumber &&
                state.Attempts[^1].Status == "requested";
        }
        return false;
    }
}
