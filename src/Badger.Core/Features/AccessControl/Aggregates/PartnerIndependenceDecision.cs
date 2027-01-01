using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     One immutable personal partner evaluation, identified by its evaluation. It holds the single materialized
///     <see cref="PartnerIndependenceEvaluationRecorded" /> fact, which carries the frozen intent it was computed from
///     and the ratified rules it relied on. The evaluation is never rewritten and never approves production
///     acceptance by itself.
/// </summary>
public sealed class PartnerIndependenceDecision : Aggregate
{
    /// <summary>Stream area of every partner evaluation.</summary>
    public const string Area = "partner-independence-decisions";

    PartnerIndependenceEvaluationRecorded? _recorded;

    /// <summary>Opens the evaluation of one client, selecting the logical operation to resolve.</summary>
    public PartnerIndependenceDecision(Uuid tenantId, Uuid evaluationId, Uuid selectedLogicalId = default)
        : base(AggregateIdentity.Create(nameof(PartnerIndependenceDecision), tenantId, evaluationId),
            new EventStreamAddress(tenantId.ToString(), Area, evaluationId.ToString()))
    {
        TenantId = tenantId;
        EvaluationId = evaluationId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<PartnerIndependenceEvaluationRecorded>(recorded =>
        {
            Acceptance.Observe(recorded);

            _recorded = recorded;
        });
    }

    /// <summary>The client tenant of the evaluation.</summary>
    public Uuid TenantId { get; }

    /// <summary>The evaluation this owner materializes.</summary>
    public Uuid EvaluationId { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The materialized evaluation fact, once recorded.</summary>
    public PartnerIndependenceEvaluationRecorded? Recorded => _recorded;

    /// <summary>Records the evaluation computed from the frozen intent; a second evaluation is never recorded.</summary>
    public Result Materialize(OperationProvenance operation, ImmutableContentRef evaluationContent,
        ImmutableContentRef ratifiedRulesContent, ImmutableContentRef intent, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(evaluationContent);
        ArgumentNullException.ThrowIfNull(ratifiedRulesContent);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (!ValidChild(operation))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A partner evaluation requires its own decision owner and authorized child operation."));
        if (_recorded is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "This evaluation is already immutable."));
        RaiseEvent(new PartnerIndependenceEvaluationRecorded(EvaluationId, evaluationContent, ratifiedRulesContent,
            operation, 1, intent, null, operationResult));
        return Result.Success;
    }

    bool ValidChild(OperationProvenance operation) =>
        TenantId != Uuid.Empty && EvaluationId != Uuid.Empty && operation.LogicalId != Uuid.Empty &&
        operation.RootOperationId == EvaluationId && operation.CausationEventId is { } cause &&
        cause != Uuid.Empty && operation.CommandKind == nameof(MaterializePartnerIndependenceDecision) &&
        operation.Owner == Stream && operation.AffectedOwner == Stream && operation.ExpectedRevisionOwner == Stream &&
        operation.FirstOwner is { } source && source.Realm == Stream.Realm &&
        source.Area == ServiceEngagementIndependence.Area && Uuid.TryParse(source.Resource, out var engagementId) &&
        engagementId != Uuid.Empty && source.Resource == engagementId.ToString();
}
