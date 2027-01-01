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
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     One immutable personal management acknowledgement, identified by its acknowledgement. It holds the single
///     materialized <see cref="EngagementManagementAcknowledged" /> fact, which carries the frozen intent it was
///     computed from. The acknowledgement is never rewritten and never approves production acceptance by itself.
/// </summary>
public sealed class EngagementManagementAcknowledgement : Aggregate
{
    /// <summary>Stream area of every management acknowledgement.</summary>
    public const string Area = "engagement-management-acknowledgements";

    EngagementManagementAcknowledged? _acknowledged;

    /// <summary>Opens the acknowledgement of one client, selecting the logical operation to resolve.</summary>
    public EngagementManagementAcknowledgement(Uuid tenantId, Uuid acknowledgementId, Uuid selectedLogicalId = default)
        : base(AggregateIdentity.Create(nameof(EngagementManagementAcknowledgement), tenantId, acknowledgementId),
            new EventStreamAddress(tenantId.ToString(), Area, acknowledgementId.ToString()))
    {
        TenantId = tenantId;
        AcknowledgementId = acknowledgementId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<EngagementManagementAcknowledged>(acknowledged =>
        {
            Acceptance.Observe(acknowledged);

            _acknowledged = acknowledged;
        });
    }

    /// <summary>The client tenant of the acknowledgement.</summary>
    public Uuid TenantId { get; }

    /// <summary>The acknowledgement this owner materializes.</summary>
    public Uuid AcknowledgementId { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The materialized acknowledgement fact, once recorded.</summary>
    public EngagementManagementAcknowledged? Acknowledged => _acknowledged;

    /// <summary>Records the acknowledgement computed from the frozen intent; a second one is never recorded.</summary>
    public Result Materialize(OperationProvenance operation, ImmutableContentRef acknowledgementContent,
        ImmutableContentRef intent, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(acknowledgementContent);
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (!ValidChild(operation))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An acknowledgement is recorded on its own decision owner and root operation."));
        if (_acknowledged is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "This acknowledgement is already immutable."));
        RaiseEvent(new EngagementManagementAcknowledged(TenantId, AcknowledgementId, acknowledgementContent, operation,
            1, intent, null, operationResult));
        return Result.Success;
    }

    bool ValidChild(OperationProvenance operation) =>
        TenantId != Uuid.Empty && AcknowledgementId != Uuid.Empty && operation.LogicalId != Uuid.Empty &&
        operation.RootOperationId == AcknowledgementId && operation.CausationEventId is { } cause &&
        cause != Uuid.Empty && operation.CommandKind == nameof(MaterializeEngagementManagementAcknowledgement) &&
        operation.Owner == Stream && operation.AffectedOwner == Stream && operation.ExpectedRevisionOwner == Stream &&
        operation.FirstOwner is { } source && source.Realm == Stream.Realm &&
        source.Area == ServiceEngagementIndependence.Area && Uuid.TryParse(source.Resource, out var engagementId) &&
        engagementId != Uuid.Empty && source.Resource == engagementId.ToString();
}
