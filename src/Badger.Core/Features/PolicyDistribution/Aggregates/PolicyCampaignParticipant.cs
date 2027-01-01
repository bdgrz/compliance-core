using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.History;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.PolicyDistribution.Aggregates;

/// <summary>
///     One person's results in one campaign, identified by <c>(campaignId, personId)</c>. It owns the exact
///     acknowledgement, completion and exception facts the campaign admitted for that included person, and embeds
///     <see cref="SourceUseReservations" />: a held campaign-closure use does not advance the logical revision. The
///     logical revision counts the applied results only. Every applied result carries the root operation id of the
///     admission it applies, so a replayed receiver can never apply an admitted result twice.
/// </summary>
public sealed class PolicyCampaignParticipant : Aggregate, ISourceUseOwner
{
    /// <summary>Stream area of every participant (the realm is the tenant).</summary>
    public const string Area = "policy-campaign-participants";

    readonly PolicyCampaignReplayCut _cut = new();
    long _revision;
    bool _hasAcknowledgement;
    bool _hasCompletion;

    /// <summary>Opens the participant of one person in one campaign, selecting the logical operation to resolve.</summary>
    public PolicyCampaignParticipant(Uuid tenantId, Uuid campaignId, Uuid personId, Uuid selectedLogicalId = default, Uuid selectedResultRootId = default)
        : base(IdentityOf(campaignId, personId),
            new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(campaignId, personId).ToString()))
    {
        (TenantId, CampaignId, PersonId) = (tenantId, campaignId, personId);
        SelectedResultRootId = selectedResultRootId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        Uses = new SourceUseReservations(Stream);
        On<PolicyAcknowledgementRecorded>(ev =>
        {


            Acceptance.Observe(ev);

            _hasAcknowledgement = true;
            Add(ev, ev.Operation);
        });
        On<TrainingCompletionRecorded>(ev =>
        {


            Acceptance.Observe(ev);

            _hasCompletion = true;
            Add(ev, ev.Operation);
        });
        On<CampaignWaiverApproved>(ev =>
        {


            Acceptance.Observe(ev);

            Add(ev, ev.Operation);
        });
        On<PolicyCampaignParticipantCampaignClosureUseAuthorized>(granted =>
        {


            Acceptance.Observe(granted);

            Uses.ApplyGranted(SourceUsePurpose.CampaignClosure, granted);
        });
        On<PolicyCampaignParticipantCampaignClosureUseSettled>(settled =>
        {


            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.CampaignClosure, settled);
        });
    }

    /// <summary>The tenant of the campaign.</summary>
    public Uuid TenantId { get; }

    /// <summary>The campaign this participant belongs to.</summary>
    public Uuid CampaignId { get; }

    /// <summary>The included person.</summary>
    public Uuid PersonId { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The held campaign-closure uses and their fences.</summary>
    public SourceUseReservations Uses { get; }

    /// <summary>The logical revision: the number of results applied to this participant.</summary>
    public long Revision => _revision;

    internal PolicyCampaignReplayCut ReplayCut => _cut;
    internal Uuid SelectedResultRootId { get; }
    internal DomainEvent? SelectedResult { get; set; }
    public bool HasAcknowledgement => _hasAcknowledgement;
    public bool HasCompletion => _hasCompletion;

    /// <summary>The identity of the participant of a campaign and person.</summary>
    public static Uuid IdentityOf(Uuid campaignId, Uuid personId) =>
        AggregateIdentity.Create(nameof(PolicyCampaignParticipant), campaignId, personId);

    /// <summary>The stream of the participant of a campaign and person.</summary>
    public static EventStreamAddress StreamOf(Uuid tenantId, Uuid campaignId, Uuid personId) =>
        new(tenantId.ToString(), Area, IdentityOf(campaignId, personId).ToString());

    /// <summary>Applies an admitted acknowledgement as a receiver fact; the caller proved the admission.</summary>
    public Result RecordAcknowledgement(OperationProvenance operation, Uuid policyId, long policyVersion,
        string contentSha256, string acknowledgementText, ActorReference performer, ActorReference recorder,
        bool recordedOnBehalf, DateTimeOffset acknowledgedAt, ImmutableContentRef intent,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var prepared = PrepareApply(operation);
        if (!prepared.IsSuccess)
            return prepared;
        if (policyId == Uuid.Empty || policyVersion < 1 || !ValidActor(performer) ||
            !ValidResult(operation, recorder, acknowledgedAt, intent, operationResult))
            return InvalidResult();
        if (_hasAcknowledgement)
            return Conflict("The person already acknowledged this campaign.");
        RaiseEvent(new PolicyAcknowledgementRecorded(TenantId, CampaignId, operation.RootOperationId, PersonId,
            policyId, policyVersion, contentSha256, acknowledgementText, performer, recorder, recordedOnBehalf,
            acknowledgedAt, operation, intent, null, operationResult));
        return Result.Success;
    }

    /// <summary>Applies an admitted completion as a receiver fact; the caller proved the admission.</summary>
    public Result RecordCompletion(OperationProvenance operation, Uuid requirementId, long requirementVersion,
        DateOnly completedOn, string source, string evidenceReference, ActorReference recorder,
        DateTimeOffset recordedAt, ImmutableContentRef intent, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var prepared = PrepareApply(operation);
        if (!prepared.IsSuccess)
            return prepared;
        if (requirementId == Uuid.Empty || requirementVersion < 1 ||
            !ValidResult(operation, recorder, recordedAt, intent, operationResult))
            return InvalidResult();
        if (_hasCompletion)
            return Conflict("A completion is already recorded for this person.");
        RaiseEvent(new TrainingCompletionRecorded(TenantId, CampaignId, operation.RootOperationId, PersonId,
            requirementId, requirementVersion, completedOn, source, evidenceReference, recorder, recordedAt,
            operation, intent, null, operationResult));
        return Result.Success;
    }

    /// <summary>Applies an admitted exception as a receiver fact; the caller proved the admission.</summary>
    public Result ApproveWaiver(OperationProvenance operation, string reason, DateOnly expiresOn,
        ActorReference approver, Uuid approverMemberId, DateTimeOffset approvedAt, ImmutableContentRef intent,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var prepared = PrepareApply(operation);
        if (!prepared.IsSuccess)
            return prepared;
        if (!ValidResult(operation, approver, approvedAt, intent, operationResult) ||
            approverMemberId == Uuid.Empty || approver.Kind != "member" ||
            !Uuid.TryParse(approver.Id, out var memberId) || memberId != approverMemberId)
            return InvalidResult();
        RaiseEvent(new CampaignWaiverApproved(TenantId, CampaignId, operation.RootOperationId, PersonId, reason,
            expiresOn, approver, approverMemberId, approvedAt, operation, intent, null, operationResult));
        return Result.Success;
    }

    /// <summary>Holds the participant's applied results for the campaign closure.</summary>
    public Result AuthorizeClosureUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A closure use is held on the participant's own stream."));
        Uses.RequireForAppend(SourceUsePurpose.CampaignClosure, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new PolicyCampaignParticipantCampaignClosureUseAuthorized(Stream, Revision, generation, intent,
            null, operation, null, null));
        return Result.Success;
    }

    /// <summary>Settles a closure use, or fences its key when it was never granted.</summary>
    public Result SettleClosureUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A settlement is recorded on the held participant stream."));
        Uses.RequireForAppend(SourceUsePurpose.CampaignClosure, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new PolicyCampaignParticipantCampaignClosureUseSettled(Stream, Revision, generation, intent,
            null, operation, null, null));
        return Result.Success;
    }

    Result PrepareApply(OperationProvenance operation)
    {
        if (TenantId == Uuid.Empty || CampaignId == Uuid.Empty || PersonId == Uuid.Empty ||
            operation.LogicalId == Uuid.Empty || operation.RootOperationId == Uuid.Empty ||
            operation.AuthoredIntentSha256 is not { Length: 64 } digest || !digest.All(Uri.IsHexDigit) ||
            string.IsNullOrWhiteSpace(operation.Episode) || operation.AcceptedAt == default ||
            operation.CommandKind != nameof(ApplyPolicyParticipantResult) || operation.Owner != Stream ||
            operation.AffectedOwner != Stream || operation.ExpectedRevisionOwner != Stream ||
            operation.FirstOwner != new PolicyDistributionCampaign(TenantId, CampaignId).Stream ||
            operation.CausationEventId is not { } cause || cause == Uuid.Empty)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An applied result requires its own participant and campaign admission provenance."));
        if (SelectedResultRootId == operation.RootOperationId && SelectedResult is not null)
            return Conflict("The admitted result was already applied to this participant.");
        if (Uses.HasActiveUse)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The participant is held by a campaign closure; its results can no longer change.", true));
        var append = _cut.Require(this, Acceptance, operation);
        if (!append.IsSuccess)
            return append;
        return SelectedResultRootId == operation.RootOperationId || Version == 0 && CommittedStreamPosition == 0
            ? Result.Success
            : Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A participant application requires its exact selected admitted root at the finalized native cut.", true));
    }

    bool Owns(Uuid tenantId, Uuid campaignId, Uuid personId, OperationProvenance operation) =>
        tenantId == TenantId && campaignId == CampaignId && personId == PersonId && operation.Owner == Stream;

    static bool ValidResult(OperationProvenance operation, ActorReference? actor, DateTimeOffset at,
        ImmutableContentRef? intent, ImmutableContentRef? result) =>
        ValidActor(actor) && operation.Actor == actor && at != default &&
        PolicyCampaignHistory.Reference(intent, ChildAdmissionIntent.Schema) &&
        PolicyCampaignHistory.Reference(result, "mutation-result-content.v1");

    static bool ValidActor(ActorReference? actor) => actor is not null &&
        !string.IsNullOrWhiteSpace(actor.Kind) && !string.IsNullOrWhiteSpace(actor.Id) &&
        !string.IsNullOrWhiteSpace(actor.Display);

    void Add(DomainEvent fact, OperationProvenance operation)
    {
        _revision++;
        if (operation.RootOperationId == SelectedResultRootId)
            SelectedResult = fact;
    }

    static Result Conflict(string message) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message));
    static Result InvalidResult() => Result.Failure(new RequestError(RequestErrorKind.Validation,
        "The participant result requires valid source identity, attribution and immutable references."));
    protected override void Apply(DomainEvent ev)
    {
        _cut.Observe(ev);
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }
}
