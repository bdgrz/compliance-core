using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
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
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Exports.Commands;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     One immutable historical preview of a client, identified by its evaluation. It holds the single materialized
///     <see cref="ClientIndependenceEvaluated" /> fact, which carries the frozen intent it was computed from. The
///     preview never grants production acceptance and is never rewritten.
/// </summary>
public sealed class ClientIndependenceDecision : Aggregate
{
    /// <summary>Stream area of every preview decision.</summary>
    public const string Area = "client-independence-decisions";

    readonly Uuid _tenantId;
    ClientIndependenceEvaluated? _evaluated;

    /// <summary>Opens the preview of one evaluation, selecting the logical operation to resolve.</summary>
    public ClientIndependenceDecision(Uuid tenantId, Uuid evaluationId, Uuid selectedLogicalId = default)
        : base(AggregateIdentity.Create(nameof(ClientIndependenceDecision), tenantId, evaluationId),
            new EventStreamAddress(tenantId.ToString(), Area, evaluationId.ToString()))
    {
        _tenantId = tenantId;
        EvaluationId = evaluationId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ClientIndependenceEvaluated>(evaluated =>
        {
            Acceptance.Observe(evaluated);

            _evaluated = evaluated;
        });
    }

    /// <summary>The evaluation this decision materializes.</summary>
    public Uuid EvaluationId { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The materialized preview fact, once recorded.</summary>
    public ClientIndependenceEvaluated? Evaluated => _evaluated;

    /// <summary>Records the preview computed from the frozen intent; a second preview is never recorded.</summary>
    public Result Materialize(OperationProvenance operation, ImmutableContentRef evaluationContent,
        ImmutableContentRef intent, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(evaluationContent);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (_tenantId == Uuid.Empty || EvaluationId == Uuid.Empty || operation.LogicalId == Uuid.Empty ||
            operation.Owner != Stream || operation.RootOperationId != EvaluationId ||
            operation.CausationEventId is null ||
            operation.CommandKind != nameof(MaterializeClientIndependencePreview) ||
            operation.FirstOwner != new ClientServiceIndependence(_tenantId).Stream ||
            operation.AffectedOwner != Stream || operation.ExpectedRevisionOwner != Stream)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A preview requires its own evaluation and the admitted client operation provenance."));
        if (_evaluated is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "This evaluation already has its immutable preview."));
        RaiseEvent(new ClientIndependenceEvaluated(_tenantId, EvaluationId, evaluationContent, operation, 1, intent,
            null, operationResult));
        return Result.Success;
    }
}
