using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.ControlMappings.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.ControlMappings.Events;
using Badger.Features.ControlMappings.Models;
using Badger.Features.Proofs.Models;
namespace Badger.Features.ControlMappings.Aggregates;

/// <summary>A bounded native line owner; full history is composed explicitly by its verified reader.</summary>
public sealed class CriterionApplicability : Aggregate
{
    public const string Area = "criterion-applicability";
    public const int MaximumTextLength = 4000;
    public const string RegistrationSchema = "CriterionApplicability.Registration.v1";
    public CriterionApplicability(Uuid tenantId, Uuid programId, Uuid editionId, string criterionIdentifier, Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, programId, editionId, criterionIdentifier), new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(tenantId, programId, editionId, criterionIdentifier).ToString()))
    {
        ProgramId = programId;
        EditionId = editionId;
        CriterionIdentifier = criterionIdentifier;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<CriterionNotApplicableProposed>(ApplyFact);
        On<CriterionApplicabilityReviewed>(ApplyFact);
        On<CriterionNotApplicableWithdrawn>(ApplyFact);
    }
    public NativeAcceptance Acceptance { get; }
    public MappingLineHeader Header { get; private set; } = new(0, 0, Uuid.Empty, null, null, false);
    public ImmutableContentRef? CurrentContent { get; private set; }
    public Uuid ProgramId { get; }
    public Uuid EditionId { get; }
    public string CriterionIdentifier { get; }
    public long Revision => Header.Revision;
    public static Uuid IdentityOf(Uuid tenantId, Uuid programId, Uuid editionId, string criterionIdentifier) =>
        AggregateIdentity.Create("CriterionApplicability", tenantId, programId, editionId, criterionIdentifier);

    public Result Apply(MappingLinePrepared prepared, ImmutableContentRef firstResponse)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        if (prepared.BeforeRevision != Revision)
            return Result.Failure(CommandFailure.ForVersion(VersionedRecordRules.StaleRevision(
                "criterion applicability decision", Revision)).ToRequestError());
        if (prepared.OwnerVersion != Version ||
            prepared.PhysicalPosition != CommittedStreamPosition || prepared.ReplayDigest != ReplayDigest ||
            prepared.Fact is not IMappingLineFact)
            return Result.Failure(new RequestError(RequestErrorKind.Conflict, "The line changed while immutable content was prepared.", true));
        var fact = prepared.Fact switch
        {
            CriterionNotApplicableProposed ev => ev with { FirstResponse = firstResponse },
            CriterionApplicabilityReviewed ev => ev with { FirstResponse = firstResponse },
            CriterionNotApplicableWithdrawn ev => ev with { FirstResponse = firstResponse },
            _ => prepared.Fact,
        };
        var admitted = MappingLineTransitions.Admit(this, Header, Acceptance, fact);
        if (!admitted.IsSuccess)
            return admitted;
        RaiseEvent(fact);
        return Result.Success;
    }

    internal string ReplayDigest { get; private set; } = MappingLineReplayDigest.Empty;

    protected override void Apply(DomainEvent ev)
    {
        ReplayDigest = MappingLineReplayDigest.Append(ReplayDigest, ev);
        base.Apply(ev);
    }

    void ApplyFact(DomainEvent fact)
    {
        var line = (IMappingLineFact)fact;
        Acceptance.Observe(fact);
        Header = line.Header;
        CurrentContent = line.Content;
    }
}
