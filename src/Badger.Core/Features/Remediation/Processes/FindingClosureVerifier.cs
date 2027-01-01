using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.History;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Projections;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Events;
namespace Badger.Features.Remediation.Processes;

/// <summary>
///     Verifies a receiver's proven source: the frozen closure intent and authored decision are read from verified
///     immutable content, and the accepted closure fact (or the terminal fact that ended it) is found on the
///     authoritative finding. The source reference only names the fact; nothing the caller states is trusted until the
///     finding confirms it.
/// </summary>
sealed class FindingClosureVerifier(IAggregateReader reader, IImmutableContentStore content, IDomainEventReader events)
{
    /// <summary>Hydrates an owner from the authoritative streams.</summary>
    public ValueTask<TAggregate> HydrateAsync<TAggregate>(TAggregate aggregate, CancellationToken ct)
        where TAggregate : Aggregate => reader.HydrateAsync(aggregate, ct);

    /// <summary>Verifies the accepted closure named by <paramref name="source" />.</summary>
    public async ValueTask<FindingClosure> VerifyAcceptedAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var closure = await ReadAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        if (closure.Error is not null)
            return closure;
        var finding = closure.Finding!;
        if (finding.AcceptedClosure(operationId) is not { } accepted)
            return FindingClosure.Failed(Transient("The accepted closure is not visible yet."));
        return source.Stream != finding.Stream || accepted.Metadata.EventId != source.EventId ||
               accepted.Metadata.AggregateVersion != source.AggregateVersion || accepted.Intent != intentReference ||
               accepted.Generation != (long)closure.Intent!.ParentGeneration
            ? FindingClosure.Failed(Permanent("The source is not the accepted closure of this finding."))
            : closure;
    }

    /// <summary>Verifies the terminal fact (closed or canceled) named by <paramref name="source" />.</summary>
    public async ValueTask<FindingClosure> VerifyTerminalAsync(NativeFactReference source,
        ImmutableContentRef intentReference, Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        var closure = await ReadAsync(source, intentReference, operationId, commandId, ct).ConfigureAwait(false);
        if (closure.Error is not null)
            return closure;
        var finding = closure.Finding!;
        if (finding.TerminalClosure(operationId) is not { } terminal)
            return FindingClosure.Failed(Transient("Neither the closure nor its cancellation is visible yet."));
        var intent = terminal switch
        {
            FindingClosedV2 closed => closed.Intent,
            FindingClosureCanceled canceled => canceled.Intent,
            FindingClosureWithdrawn withdrawn => withdrawn.CanceledReview?.Intent,
            _ => null,
        };
        return source.Stream != finding.Stream || terminal.Metadata.EventId != source.EventId ||
               terminal.Metadata.AggregateVersion != source.AggregateVersion || intent != intentReference
            ? FindingClosure.Failed(Permanent("The source is not the terminal fact of this closure."))
            : closure;
    }

    async ValueTask<FindingClosure> ReadAsync(NativeFactReference source, ImmutableContentRef intentReference,
        Uuid operationId, Uuid commandId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(intentReference);
        if (!Uuid.TryParse(source.Stream.Realm, CultureInfo.InvariantCulture, out var tenant))
            return FindingClosure.Failed(Permanent("The closure source is not a tenant finding stream."));
        ClosureIntent intent;
        ClosureDecision decision;
        try
        {
            intent = await FindingContent.ReadAsync<ClosureIntent>(content, tenant, intentReference, ct)
                .ConfigureAwait(false);
            decision = await FindingContent.ReadAsync<ClosureDecision>(content, tenant, intent.AuthoredDecision, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentUnavailableException exception)
        {
            return FindingClosure.Failed(Transient($"The frozen closure cannot be verified: {exception.Message}"));
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return FindingClosure.Failed(Permanent($"The frozen closure cannot be verified: {exception.Message}"));
        }

        if (intent.Header.RootOperationId != operationId || intent.ParentKind != ClosureParentKind.Finding ||
            intent.ParentId == Uuid.Empty || decision.ProgramId == Uuid.Empty || decision.DecisionId != operationId)
            return FindingClosure.Failed(Permanent("The command differs from the frozen closure intent."));
        var finding = await reader.HydrateAsync(new FindingAggregate(tenant, decision.ProgramId, intent.ParentId,
            commandId, operationId), ct).ConfigureAwait(false);
        try
        {
            var history = await FindingHistory.ReadAsync(events, finding, ct).ConfigureAwait(false);
            if (!await MatchesProposalAsync(finding, history, intent, decision, tenant, ct).ConfigureAwait(false))
                return FindingClosure.Failed(Permanent("The frozen review differs from its exact committed closure proposal and reviewer."));
            return new FindingClosure(null, finding, intent, decision, tenant, history);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            return FindingClosure.Failed(new RequestError(RequestErrorKind.Conflict,
                $"The exact finding source cannot be verified: {exception.Message}", exception is ImmutableContentUnavailableException));
        }
    }

    async ValueTask<bool> MatchesProposalAsync(FindingAggregate finding, FindingHistorySnapshot history,
        ClosureIntent intent, ClosureDecision decision, Uuid tenant, CancellationToken ct)
    {
        var accepted = history.AcceptedClosure(intent.Header.RootOperationId);
        if (accepted is null)
            return true;
        if (accepted.Review is not { } review)
            return decision.Review is null && decision.ProposalSource is null;
        if (decision.Review != review || decision.ProposalSource is not { } source || source.Stream != finding.Stream ||
            history.FactById(source.EventId) is not FindingClosureProposed proposal ||
            proposal.Metadata.AggregateVersion != source.AggregateVersion || proposal.Revision >= accepted.Revision ||
            proposal.ClosureId != review.ClosureId || proposal.ProposalRevision != review.ProposalRevision ||
            intent.Header != FindingContent.Header(accepted.Operation, accepted.Operation.AcceptedAt) ||
            intent.AdmittedChildren != proposal.ActionsReliedOn || decision.ClosedBy != review.ReviewedBy ||
            decision.CloserMemberId != review.ReviewerMemberId || decision.DecidedAt != review.ReviewedAt ||
            decision.SeparationOfDutiesWaiverId != review.Waiver?.WaiverId ||
            decision.VerificationRationale != proposal.Terms.VerificationRationale || decision.Rationale != proposal.Terms.Rationale ||
            decision.ResolutionEvidence is null || !decision.ResolutionEvidence.SequenceEqual(FindingClosureProposalSources.References(proposal.Terms)))
            return false;
        if (review.Waiver is null)
            return intent.WaiverProof is null;
        return intent.WaiverProof is { } reference && await FindingContent.ReadAsync<SeparationOfDutiesWaiverProof>(
            content, tenant, reference, ct).ConfigureAwait(false) == review.Waiver;
    }

    static RequestError Permanent(string message) => new(RequestErrorKind.Conflict, message, false);

    static RequestError Transient(string message) => new(RequestErrorKind.Conflict, message, true);
}
