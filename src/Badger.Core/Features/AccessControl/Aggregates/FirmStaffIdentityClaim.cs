using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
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
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     The permanent claim of one canonical user by exactly one staff record. Deactivating a staff member never
///     releases the claim.
/// </summary>
public sealed class FirmStaffIdentityClaim : Aggregate
{
    /// <summary>Stream area of every canonical-user claim.</summary>
    public const string Area = "firm-staff-identity-claims";

    FirmStaffIdentityClaimed? _claimed;

    /// <summary>Opens the claim of one canonical user, selecting the logical operation to resolve.</summary>
    public FirmStaffIdentityClaim(Uuid userId, Uuid selectedLogicalId = default)
        : base(AggregateIdentity.Create(nameof(FirmStaffIdentityClaim), userId),
            new EventStreamAddress(FirmStaffContent.Realm, Area, userId.ToString()))
    {
        UserId = userId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<FirmStaffIdentityClaimed>(claimed =>
        {
            Acceptance.Observe(claimed);

            _claimed = claimed;
        });
    }

    /// <summary>The canonical user this claim owns.</summary>
    public Uuid UserId { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>True once a staff record claimed the user.</summary>
    public bool IsClaimed => _claimed is not null;

    /// <summary>The claim fact, once recorded.</summary>
    public FirmStaffIdentityClaimed? Claimed => _claimed;

    /// <summary>The staff member holding the claim: the root operation of the registration that claimed it.</summary>
    public Uuid? ClaimedByStaffMemberId => _claimed?.Operation.RootOperationId;

    /// <summary>Claims the user for the registration of <paramref name="operation" />.</summary>
    public Result Claim(OperationProvenance operation, ImmutableContentRef intent)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (UserId == Uuid.Empty || operation.LogicalId == Uuid.Empty || operation.Owner != Stream ||
            operation.RootOperationId == Uuid.Empty || operation.Actor is null ||
            operation.Actor.Kind != "platform_operator" || operation.CommandKind != nameof(ClaimFirmStaffIdentity) ||
            operation.CausationEventId is null || operation.FirstOwner != new FirmStaffRecord(operation.RootOperationId).Stream ||
            operation.AffectedOwner != Stream || operation.ExpectedRevisionOwner != Stream ||
            operation.OriginalExpectedRevision != 0)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A claim requires a canonical user and the exact registration child provenance."));
        if (_claimed is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The canonical user is permanently claimed.", false));
        RaiseEvent(new FirmStaffIdentityClaimed(Stream, 1, FirmStaffEffects.Generation, intent, null, operation,
            null, null));
        return Result.Success;
    }
}
