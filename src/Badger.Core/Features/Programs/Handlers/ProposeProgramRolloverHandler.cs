using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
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
using Badger.Features.Examinations.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Readers;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Programs.Handlers;

/// <summary>Proposes carry-forward choices against a closed Type II period and its auditor outcome.</summary>
public sealed class ProposeProgramRolloverHandler(IAggregateExecutor executor,
    IAggregateReader reader, TypeIIPeriodReader periods, TimeProvider clock) : IRequestHandler<ProposeProgramRollover>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<ProposeProgramRollover> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (!ExaminationCommandActor.TryGet(context.Actor, context.Invocation, request.TenantId,
                out var actorMemberId, out var actorDisplay))
            return Result.Failure(new RequestError(RequestErrorKind.Forbidden,
                "A program rollover proposal requires a personal HTTP actor."));
        if (request.TenantId == Uuid.Empty || request.ProgramId == Uuid.Empty ||
            request.RolloverId == Uuid.Empty || request.Content is null ||
            request.Content.SourcePeriodId == Uuid.Empty || request.Content.AuditOutcomeId == Uuid.Empty)
            return Invalid("A rollover proposal requires exact completed-period and auditor-outcome identities.");

        var periodRead = await periods.TryReadAsync(request.TenantId, request.ProgramId, request.Content.SourcePeriodId, ct).ConfigureAwait(false);
        if (!periodRead.IsSuccess)
            return Result.Failure(periodRead.Error!);
        var sourcePeriod = periodRead.Value;
        if (sourcePeriod.View is not { } periodView)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The source Type II period was not found in this program."));
        if (periodView.Status != "closed" || periodView.CloseSnapshots.Count == 0)
            return Conflict("A rollover can be proposed only from a frozen, closed Type II period.");

        var outcome = await reader.HydrateAsync(new AuditOutcome(request.TenantId,
            request.ProgramId, request.Content.AuditOutcomeId), ct).ConfigureAwait(false);
        if (outcome.Current is not { } outcomeView)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound,
                "The auditor outcome was not found in this program."));

        var now = clock.GetUtcNow();
        var latestSnapshot = periodView.CloseSnapshots[^1];
        if (now == default || now < latestSnapshot.RecordedAt || now < outcomeView.RecordedAt ||
            outcomeView.RecordedAt < latestSnapshot.RecordedAt ||
            outcomeView.Content.IssuedOn > DateOnly.FromDateTime(now.UtcDateTime))
            return Conflict("A rollover requires a completed close and an auditor outcome recorded before the proposal.");

        return await executor.ExecuteAsync(new ProgramRollover(request.TenantId,
                request.ProgramId, request.RolloverId), aggregate =>
                CommandFailureRequestAdapter.ToOutcome(aggregate.Propose(request.Content,
                    periodView, outcomeView, actorMemberId, actorDisplay, now)), context, ct)
            .ConfigureAwait(false);
    }

    static Result Invalid(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Validation, message));

    static Result Conflict(string message) =>
        Result.Failure(new RequestError(RequestErrorKind.Conflict, message));
}
