using Badger.Execution.Persistence;
using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Aggregates;
/// <summary>One compact risk evaluation owner; immutable history is reconstructed outside command state.</summary>
public sealed class RiskEvaluation : Aggregate
{
    public const string Area = "risk-evaluations";
    public const string Inherent = "inherent";
    public const string Target = "target";
    public const string Residual = "residual";
    public const string ComplianceLead = "compliance_lead";
    public const string Executive = "executive";
    public Uuid TenantId { get; }
    public Uuid ProgramId => Header?.ProgramId ?? Uuid.Empty;
    public long Revision => Header?.Revision ?? 0;
    public long NativeSequence { get; private set; }
    public RiskEvaluationAuthorityHeader? Header { get; private set; }
    public ImmutableContentRef? CurrentAuthority { get; private set; }
    public NativeAcceptance Acceptance { get; }
    public RiskEvaluation(Uuid tenantId, Uuid riskId, Uuid selectedLogicalId = default)
        : base(riskId, new EventStreamAddress(tenantId.ToString(), Area, riskId.ToString()))
    {
        TenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<RiskAssessmentRecorded>(ApplyFact);
        On<RiskTreatmentChosen>(ApplyFact);
        On<RiskAccepted>(ApplyFact);
    }
    public Result Append(DomainEvent value, FrozenRiskEvaluationMutation frozen, long sequence, ulong physicalPosition)
    {
        if (NativeSequence != sequence || CommittedStreamPosition != physicalPosition)
            return Failure("The evaluation changed while its exact authority was prepared.", true);
        IRiskEvaluationFact fact;
        try
        { fact = RiskEvaluationNativeFact.Require(value); }
        catch (ImmutableContentIntegrityException) { return Failure("The evaluation native provenance is invalid."); }
        if (!RiskEvaluationContent.WellFormed(frozen.Mutation) || frozen.Before.TenantId != TenantId || frozen.Before.RiskId != Id ||
            (Header is null ? frozen.Before.Revision != 0 : RiskEvaluationContent.Header(frozen.Before) != Header) ||
            frozen.Header != fact.Header || frozen.Change != fact.ChangeContent || frozen.CurrentAuthority != fact.CurrentAuthorityContent ||
            frozen.CommandKind != fact.Operation.CommandKind ||
            RiskEvaluationContent.LogicalId(frozen.Mutation) != fact.Operation.LogicalId ||
            RiskEvaluationContent.Actor(frozen.Mutation) != fact.Operation.Actor || RiskEvaluationContent.At(frozen.Mutation) != fact.Operation.AcceptedAt ||
            !RiskEvaluationContent.InScope(frozen.Mutation, frozen.Header) || !RiskEvaluationContent.BindingMatches(frozen.Mutation, fact.Operation) ||
            !RiskEvaluationContent.Verify(frozen))
            return Failure("The evaluation mutation differs from its exact verified local transition.");
        try
        {
            Validate(value, fact);
            if (DomainEventPayload.Size(value) > DomainEventPayload.MaximumBytes)
                return Failure("The compact native evaluation fact exceeds the bounded envelope.");
        }
        catch (ImmutableContentIntegrityException)
        {
            return Failure("The evaluation native provenance is invalid.");
        }
        RaiseEvent(value);
        return Result.Success;
    }
    void ApplyFact(DomainEvent value)
    {
        var fact = (IRiskEvaluationFact)value;
        Header = fact.Header;
        CurrentAuthority = fact.CurrentAuthorityContent;
        NativeSequence = fact.NativeSequence;
        Acceptance.Observe(value);
    }
    void Validate(DomainEvent value, IRiskEvaluationFact fact)
    {
        RiskEvaluationNativeFact.Require(value);
        if (fact.TenantId != TenantId || fact.RiskId != Id || Header is not null && fact.ProgramId != Header.ProgramId ||
            fact.Revision != Revision + 1 || fact.NativeSequence != NativeSequence + 1 ||
            fact.Header.AssessmentCount != (Header?.AssessmentCount ?? 0) + (value is RiskAssessmentRecorded ? 1 : 0) ||
            fact.Header.AcceptanceCount != (Header?.AcceptanceCount ?? 0) + (value is RiskAccepted ? 1 : 0))
            throw new ImmutableContentIntegrityException("A native evaluation fact requires its exact owner revision and current authority counts.");
    }

    static Result Failure(string message, bool transient = false) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
