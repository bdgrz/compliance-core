using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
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
using Badger.Features.Kernel.Services;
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
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
using Badger.Features.Readiness.Events;
namespace Badger.Features.Readiness.Aggregates;

/// <summary>
///     One immutable readiness assessment: the rule version, as-of time, exact inputs, findings and gaps computed from
///     the frozen inputs of one run. The stream holds exactly one fact at the assessment's own revision one; a
///     computation is a receiver fact of the run process and never a public command. Reducers never read content or
///     another owner.
/// </summary>
public sealed class ReadinessAssessment : Aggregate
{
    /// <summary>Stream area of every readiness assessment (the realm is the tenant).</summary>
    public const string Area = "readiness-assessments";

    /// <summary>The identity owner type of a readiness assessment.</summary>
    public const string OwnerType = "ReadinessAssessment";

    readonly Uuid _tenantId;
    readonly Uuid _programId;
    readonly Uuid _assessmentId;
    ReadinessAssessmentRecorded? _recorded;

    /// <summary>Opens one assessment, selecting the logical operation to resolve.</summary>
    public ReadinessAssessment(Uuid tenantId, Uuid programId, Uuid assessmentId, Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, programId, assessmentId),
            new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(tenantId, programId, assessmentId).ToString()))
    {
        (_tenantId, _programId, _assessmentId) = (tenantId, programId, assessmentId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ReadinessAssessmentRecorded>(Apply);
    }

    /// <summary>The identity of the assessment of a program.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid programId, Uuid assessmentId) =>
        AggregateIdentity.Create(OwnerType, tenantId, programId, assessmentId);

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The assessment identity.</summary>
    public Uuid AssessmentId => _assessmentId;

    /// <summary>The program the assessment belongs to.</summary>
    public Uuid ProgramId => _programId;

    /// <summary>The assessment's own logical revision: zero before it is computed, one afterwards.</summary>
    public long Revision => _recorded is null ? 0 : 1;

    /// <summary>True once the assessment was computed.</summary>
    public bool IsRecorded => _recorded is not null;

    /// <summary>The recorded fact, once computed.</summary>
    public ReadinessAssessmentRecorded? Recorded => _recorded;

    /// <summary>Checks that the assessment can still be computed.</summary>
    public Result PrepareRecord() => _recorded is null
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict,
            "The readiness assessment was already computed by another operation."));

    /// <summary>Records the computed assessment as a receiver fact at the assessment's revision one.</summary>
    public Result Record(OperationProvenance operation, string ruleVersion, DateTimeOffset asOf, Uuid? editionId,
        string inputFingerprint, ImmutableContentRef inputs, ImmutableContentRef findings, ImmutableContentRef gaps,
        ImmutableContentRef accessReviewScopes, Uuid runnerMemberId, ActorReference runBy, DateTimeOffset runAt,
        ImmutableContentRef intent)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        var prepared = PrepareRecord();
        if (!prepared.IsSuccess)
            return prepared;
        if (operation.Owner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A computation is recorded on the assessment's own stream."));
        RaiseEvent(new ReadinessAssessmentRecorded(_tenantId, _programId, 1, _assessmentId, ruleVersion, asOf,
            editionId, inputFingerprint, inputs, findings, gaps, accessReviewScopes, runnerMemberId, runBy, runAt,
            operation, intent, null, null));
        return Result.Success;
    }

    void Apply(ReadinessAssessmentRecorded ev)
    {
        Acceptance.Observe(ev);

        _recorded = ev;
    }
}
