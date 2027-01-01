using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Remediation.Services;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Commands;
using Badger.Features.Workforce.Models;
using Badger.Features.Content.Persistence;
namespace Badger.Features.Remediation.Reactors;
/// <summary>
///     Maps a committed reviewer's explicit raise decision into findings. Failed or skipped attestations remain
///     facts for review; they do not decide whether a finding exists. Every emitted identity derives from the
///     exact committed review so replay never duplicates it.
/// </summary>
public sealed partial class ControlOccurrenceFindingReactor(IRequestBus bus, IImmutableContentStore content, ISourceFactResolver sources)
    : IReactor,
      IReactorHandler<ControlOccurrenceAttested>, IReactorHandler<ControlOccurrenceReviewed>
{
    public const string WorkloadName = "ControlOccurrenceFindingsV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ControlOccurrenceAttested> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context,
            new ControlOccurrence(ev.TenantId, ev.ProgramId, ev.ControlId, ev.OccurrenceId).Stream, ct).ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        _ = await ReadAsync<ControlAttestationView>(context, ev.AttestationContent, ct).ConfigureAwait(false);
        return Result.Success;
    }

    public async ValueTask<Result> HandleAsync(IReactorContext<ControlOccurrenceReviewed> context,
        CancellationToken ct)
    {
        var ev = context.Trigger;
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context,
            new ControlOccurrence(ev.TenantId, ev.ProgramId, ev.ControlId, ev.OccurrenceId).Stream, ct).ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        var review = await ReadAsync<ControlOccurrenceReviewView>(context, ev.ReviewContent, ct)
            .ConfigureAwait(false);
        if (review.FindingDecision != "raise")
            return Result.Success;
        if (review.RequestedActions.Count == 0)
        {
            var rationale = string.IsNullOrWhiteSpace(review.FindingRationale) ? review.Rationale : review.FindingRationale;
            return await bus.SendAsync(new RaiseOccurrenceFinding(ev.TenantId, ev.ProgramId,
                Uuid.CreateVersion5(review.DecisionId, "finding"), ev.ControlId, ev.OccurrenceId,
                review.DecisionId.ToString(), "occurrence_review", rationale.Trim()), context, ct).ConfigureAwait(false);
        }
        for (var index = 0; index < review.RequestedActions.Count; index++)
        {
            var reactionOutcome1 = await bus.SendAsync(new RaiseOccurrenceFinding(ev.TenantId, ev.ProgramId,
                Uuid.CreateVersion5(review.DecisionId, "requested-action-" +
                    index.ToString(CultureInfo.InvariantCulture)), ev.ControlId, ev.OccurrenceId,
                review.DecisionId.ToString(), "occurrence_review", review.RequestedActions[index]),
                context, ct).ConfigureAwait(false);
            if (!reactionOutcome1.IsSuccess)
                return reactionOutcome1;
        }

        return Result.Success;
    }

    async ValueTask<T> ReadAsync<T>(IReactorContext context, ImmutableContentRef reference, CancellationToken ct)
        where T : notnull
    {
        try
        {
            return await content.ReadJsonAsync<T>(context.Source.Stream.Realm, reference, ct).ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                $"The occurrence content cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }
    }
}
