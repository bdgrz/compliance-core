using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.Applications.Commands;
using Badger.Features.Applications.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Aggregates;

/// <summary>Bounded scope-decision authority for one instance, independent of its immutable effective-date history.</summary>
public sealed class SystemInstanceAccessReviewScope : Aggregate
{
    public const string Included = "included";
    public const string Excluded = "excluded";
    readonly Uuid _tenantId;
    AccessReviewScopeDecided? _latest;

    public SystemInstanceAccessReviewScope(Uuid tenantId, Uuid systemInstanceId, Uuid selectedLogicalId = default)
        : base(systemInstanceId, new EventStreamAddress(tenantId.ToString(), AccessReviewScopeStreams.Area,
            systemInstanceId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<AccessReviewScopeDecided>(ApplyFact);
    }

    public NativeAcceptance Acceptance { get; }
    public long Revision => _latest?.Sequence ?? 0;
    public AccessReviewScopeDecided? Latest => _latest;

    /// <summary>The stable operation identity for the existing personal contract's original decision count.</summary>
    public static Uuid OperationId(Uuid tenant, Uuid application, Uuid instance, long expectedCount) =>
        SystemInstanceAccessReviewScopeIdentity.For(tenant, application, instance, expectedCount);

    public Result PrepareDecide(long expectedCount, DateTimeOffset effectiveFrom)
    {
        if (expectedCount != Revision)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The instance has {Revision} scope decisions; expected {expectedCount}."));
        return _latest is { } prior && effectiveFrom < prior.EffectiveFrom
            ? Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A new scope decision cannot take effect before the decision it supersedes."))
            : Result.Success;
    }

    public Result Record(OperationProvenance operation, Uuid applicationId, long instanceRevision,
        DateTimeOffset effectiveFrom, ImmutableContentRef content, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        if (_latest is not null && _latest.ApplicationId != applicationId)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The system instance was not found."));
        if (operation.OriginalExpectedRevision is not { } expected || expected > (ulong)long.MaxValue)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The original native revision is required."));
        var prepared = PrepareDecide((long)expected, effectiveFrom);
        if (!prepared.IsSuccess)
            return prepared;
        if (!NativeOwnerHistory.IsOwnRoot(this, operation, nameof(DecideAccessReviewScope), (ulong)Revision))
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "The decision has another native owner or parent."));
        RaiseEvent(new AccessReviewScopeDecided(_tenantId, applicationId, Id, instanceRevision,
            operation.LogicalId, Revision + 1, effectiveFrom, content, operation, firstResponse, operationResult));
        return Result.Success;
    }

    void ApplyFact(AccessReviewScopeDecided fact)
    {
        Acceptance.Observe(fact);

        _latest = fact;
    }
}
