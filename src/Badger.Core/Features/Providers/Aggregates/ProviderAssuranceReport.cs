using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Examinations.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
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
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Contracts;
using Badger.Features.SourceUse.Models;
using Badger.Features.SourceUse.Services;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Providers.Aggregates;

/// <summary>
///     One assurance report of one provider: its first record and every revision, independent of every other
///     report. The logical revision counts this owner's revisions only. The owner embeds
///     <see cref="SourceUseReservations" />: a held provider review does not advance the revision but refuses a
///     revision until the review is recorded or canceled, so a review always binds the exact revision it relied on.
/// </summary>
public sealed class ProviderAssuranceReport : Aggregate, ISourceUseOwner
{
    readonly Uuid _tenantId;
    readonly Uuid _providerId;
    readonly Uuid _reportId;
    DomainEvent? _latest;
    ImmutableContentRef? _content;
    long _revision;
    long _providerRevision;

    /// <summary>Opens the report of one provider, selecting the logical operation to resolve.</summary>
    public ProviderAssuranceReport(Uuid tenantId, Uuid providerId, Uuid reportId, Uuid selectedLogicalId = default)
        : base(ProviderAssuranceStreams.ReportIdentity(tenantId, providerId, reportId),
            ProviderAssuranceStreams.Report(tenantId, providerId, reportId))
    {
        _tenantId = tenantId;
        _providerId = providerId;
        _reportId = reportId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        Uses = new SourceUseReservations(Stream);
        On<AssuranceReportRecorded>(recorded =>
        {
            Acceptance.Observe(recorded);

            _revision = 1;
            Latest(recorded, recorded.ContentContent, recorded.ProviderRevision);
        });
        On<AssuranceReportRevised>(revised =>
        {
            Acceptance.Observe(revised);

            _revision = revised.Revision;
            Latest(revised, revised.ContentContent, revised.ProviderRevision);
        });
        On<ProviderAssuranceReportProviderReviewUseAuthorized>(granted =>
        {
            Acceptance.Observe(granted);

            Uses.ApplyGranted(SourceUsePurpose.ProviderReview, granted);
        });
        On<ProviderAssuranceReportProviderReviewUseSettled>(settled =>
        {
            Acceptance.Observe(settled);
            Uses.ApplySettled(SourceUsePurpose.ProviderReview, settled);
        });
    }

    /// <summary>The active grants, receiver generation and fences of this report's source uses.</summary>
    public SourceUseReservations Uses { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The provider this report belongs to; it never changes.</summary>
    public Uuid ProviderId => _providerId;

    /// <summary>The report this owner holds.</summary>
    public Uuid ReportId => _reportId;

    /// <summary>True once the report was recorded.</summary>
    public bool Exists => _revision > 0;

    /// <summary>The logical revision: 1 for the first record, then one per revision of this report.</summary>
    public long Revision => _revision;

    /// <summary>The fact that carries the current content; its event id and version identify the held fact.</summary>
    public DomainEvent? LatestFact => _latest;

    /// <summary>The immutable content of the current revision.</summary>
    public ImmutableContentRef? LatestContent => _content;

    /// <summary>The provider revision observed when the current revision was recorded.</summary>
    public long LatestProviderRevision => _providerRevision;

    /// <summary>Checks the creation guard without raising anything.</summary>
    public Result PrepareRecord() => _revision == 0
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict, "The assurance report identity already exists."));

    /// <summary>Accepts the report as the first native fact of its logical identity.</summary>
    public Result Record(OperationProvenance operation, ImmutableContentRef content, long providerRevision,
        ActorReference actor, DateTimeOffset recordedAt, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId != _reportId || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An assurance report is the logical operation of its own report owner."));
        var prepared = PrepareRecord();
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new AssuranceReportRecorded(_tenantId, _reportId, _providerId, _reportId, content, providerRevision,
            actor, recordedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Checks the revision guards without raising anything.</summary>
    public Result PrepareRevise(long expectedRevision)
    {
        if (_revision == 0)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The assurance report was not found."));
        if (expectedRevision != _revision)
            return Result.Failure(VersionedRecordRules.StaleRevision("assurance report", _revision).ToRequestError());
        return Uses.HasActiveUse
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "A provider review holds this report revision; retry after it is recorded or canceled.", true))
            : Result.Success;
    }

    /// <summary>Accepts a revision as the native fact of its logical command.</summary>
    public Result Revise(OperationProvenance operation, long expectedRevision, ImmutableContentRef content,
        long providerRevision, ActorReference actor, DateTimeOffset recordedAt, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.LogicalId == Uuid.Empty || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A report revision requires its own logical operation."));
        var prepared = PrepareRevise(expectedRevision);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new AssuranceReportRevised(_tenantId, _reportId, _providerId, operation.LogicalId, _revision + 1,
            content, providerRevision, actor, recordedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Holds this exact report revision for a provider review; the revision does not advance.</summary>
    public Result AuthorizeProviderReviewUse(OperationProvenance operation, ImmutableContentRef intent,
        long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (_revision == 0 || operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "Only a recorded report can be held, on its own stream.", true));
        Uses.RequireForAppend(SourceUsePurpose.ProviderReview, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new ProviderAssuranceReportProviderReviewUseAuthorized(Stream, _revision, generation, intent, null,
            operation, null, null));
        return Result.Success;
    }

    /// <summary>Settles a provider review use, or fences its key when no grant exists yet.</summary>
    public Result SettleProviderReviewUse(OperationProvenance operation, ImmutableContentRef intent, long generation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A settlement is recorded on the held report stream."));
        Uses.RequireForAppend(SourceUsePurpose.ProviderReview, operation, generation, Version, CommittedStreamPosition);
        RaiseEvent(new ProviderAssuranceReportProviderReviewUseSettled(Stream, _revision, generation, intent, null,
            operation, null, null));
        return Result.Success;
    }

    /// <summary>The provenance of an operation on this owner; the owner is its own first, affected and revision scope.</summary>
    public OperationProvenance Provenance(Uuid commandId, string commandKind, ActorReference actor, string episode,
        ulong? originalExpectedRevision, string authoredIntentSha256, DateTimeOffset acceptedAt) =>
        new(commandId, commandId, null, commandKind, actor, Stream, episode, originalExpectedRevision,
            authoredIntentSha256, acceptedAt, Stream, Stream);

    void Latest(DomainEvent fact, ImmutableContentRef content, long providerRevision)
    {
        _latest = fact;
        _content = content;
        _providerRevision = providerRevision;
    }
    protected override void Apply(DomainEvent ev)
    {
        base.Apply(ev);
        Uses.ObserveOwnerFact(ev);
    }
}
