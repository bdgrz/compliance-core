using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Aggregates;

/// <summary>
///     One immutable personal due-diligence review: the admitted request, then either its recording or its
///     cancellation. The owner is independent of every other review; admission is the root fact and recovers forward
///     once recorded.
/// </summary>
public sealed class ProviderAssuranceReview : Aggregate
{
    /// <summary>The only generation of a review; a canceled review is never retried under its identity.</summary>
    public const long Generation = 0;

    readonly Uuid _tenantId;
    readonly Uuid _reviewId;
    ProviderReviewRequested? _requested;
    ProviderReviewRecorded? _recorded;
    ProviderReviewCanceled? _canceled;

    /// <summary>Opens the review, selecting the logical operation to resolve.</summary>
    public ProviderAssuranceReview(Uuid tenantId, Uuid reviewId, Uuid selectedLogicalId = default)
        : base(ProviderAssuranceStreams.ReviewIdentity(tenantId, reviewId),
            ProviderAssuranceStreams.Review(tenantId, reviewId))
    {
        _tenantId = tenantId;
        _reviewId = reviewId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ProviderReviewRequested>(requested =>
        {
            Acceptance.Observe(requested);

            _requested = requested;
        });
        On<ProviderReviewRecorded>(recorded =>
        {
            Acceptance.Observe(recorded);

            _recorded = recorded;
        });
        On<ProviderReviewCanceled>(canceled =>
        {
            Acceptance.Observe(canceled);

            _canceled = canceled;
        });
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The review this owner holds.</summary>
    public Uuid ReviewId => _reviewId;

    /// <summary>The admitted request, once accepted.</summary>
    public ProviderReviewRequested? Requested => _requested;

    /// <summary>The recording, once it happened.</summary>
    public ProviderReviewRecorded? Recorded => _recorded;

    /// <summary>The cancellation, once it happened.</summary>
    public ProviderReviewCanceled? Canceled => _canceled;

    /// <summary>True when a request was admitted and neither recorded nor canceled.</summary>
    public bool IsPending => _requested is not null && _recorded is null && _canceled is null;

    /// <summary>Checks the admission guard without raising anything.</summary>
    public Result PrepareAdmit() => _requested is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The provider review identity already exists."));

    /// <summary>Admits the review as the root native fact of its logical identity.</summary>
    public Result Admit(OperationProvenance operation, ImmutableContentRef intent, ImmutableContentRef firstResponse)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(firstResponse);
        if (operation.LogicalId != _reviewId || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A provider review is the logical operation of its own review owner."));
        var prepared = PrepareAdmit();
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new ProviderReviewRequested(Stream, 0, Generation, intent, null, operation, firstResponse, null));
        return Result.Success;
    }

    /// <summary>Records the pending review; the report uses it requires were proven by the caller.</summary>
    public Result Complete(OperationProvenance operation, ImmutableContentRef content, long providerRevision,
        string? providerMateriality, long? assuranceReportRevision, ActorReference actor, DateTimeOffset recordedAt,
        Uuid providerId, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || !IsPending)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only a pending review can be recorded, on its own stream."));
        RaiseEvent(new ProviderReviewRecorded(_tenantId, _reviewId, providerId, _reviewId, content, providerRevision,
            providerMateriality, assuranceReportRevision, actor, recordedAt, operation, _requested!.Intent, null,
            operationResult));
        return Result.Success;
    }

    /// <summary>Cancels the pending review; a recorded review is never canceled.</summary>
    public Result Cancel(OperationProvenance operation, ImmutableContentRef failureProof)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(failureProof);
        if (operation.Owner != Stream || !IsPending)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only a pending review can be canceled, on its own stream."));
        RaiseEvent(new ProviderReviewCanceled(Stream, 0, Generation, _requested!.Intent, failureProof, operation, null,
            null));
        return Result.Success;
    }

    /// <summary>The provenance of an operation on this owner; the owner is its own first, affected and revision scope.</summary>
    public OperationProvenance Provenance(Uuid logicalId, Uuid rootOperationId, Uuid? causationEventId,
        string commandKind, ActorReference actor, string episode, ulong? originalExpectedRevision,
        string authoredIntentSha256, DateTimeOffset acceptedAt) =>
        new(logicalId, rootOperationId, causationEventId, commandKind, actor, Stream, episode,
            originalExpectedRevision, authoredIntentSha256, acceptedAt, Stream, Stream);
}
