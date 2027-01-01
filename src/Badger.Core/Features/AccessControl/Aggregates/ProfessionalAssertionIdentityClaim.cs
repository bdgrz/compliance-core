using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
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
using Badger.Features.Operations.History;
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
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.AccessControl.Aggregates;

/// <summary>
///     The permanent global claim of one signed assertion identity. The claim binds the complete verified tuple (the
///     frozen change intent it points to) and is never released, so an assertion identity cannot be recycled for a
///     different digest, designation, subject, duty or scope.
/// </summary>
public sealed class ProfessionalAssertionIdentityClaim : Aggregate
{
    /// <summary>Stream area of every assertion claim.</summary>
    public const string Area = "professional-assertion-identity-claims";

    ProfessionalAssertionIdentityClaimed? _claimed;

    /// <summary>Opens the claim of one assertion, selecting the logical operation to resolve.</summary>
    public ProfessionalAssertionIdentityClaim(Uuid assertionId, Uuid selectedLogicalId = default)
        : base(AggregateIdentity.Create(nameof(ProfessionalAssertionIdentityClaim), assertionId),
            new EventStreamAddress(ProfessionalDutyContent.Realm, Area, assertionId.ToString()))
    {
        AssertionId = assertionId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<ProfessionalAssertionIdentityClaimed>(claimed =>
        {
            Acceptance.Observe(claimed);

            _claimed = claimed;
        });
    }

    /// <summary>The assertion identity this claim owns.</summary>
    public Uuid AssertionId { get; }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>True once a change claimed the assertion.</summary>
    public bool IsClaimed => _claimed is not null;

    /// <summary>The claim fact, once recorded.</summary>
    public ProfessionalAssertionIdentityClaimed? Claimed => _claimed;

    /// <summary>Claims the assertion for the change of <paramref name="operation" />.</summary>
    public Result Claim(OperationProvenance operation, ImmutableContentRef intent)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(intent);
        if (AssertionId == Uuid.Empty || operation.LogicalId == Uuid.Empty || operation.Owner != Stream ||
            operation.RootOperationId != AssertionId)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A claim is recorded on its own assertion stream."));
        if (_claimed is not null)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The signed assertion identity is permanently claimed.", false));
        RaiseEvent(new ProfessionalAssertionIdentityClaimed(Stream, 1, ProfessionalDutyEffects.Generation, intent,
            null, operation, null, null));
        return Result.Success;
    }
}
