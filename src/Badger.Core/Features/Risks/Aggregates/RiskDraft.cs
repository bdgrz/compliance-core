using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.Risks.Contracts;
using Badger.Features.Risks.Rules;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
namespace Badger.Features.Risks.Aggregates;

/// <summary>Current compact risk identity and one selected native acceptance; narrative and history are read composition.</summary>
public sealed class RiskDraft : Aggregate
{
    public const string Area = "risks";
    public const int MaximumDraftEventPayloadBytes = 48 * 1024;
    readonly Uuid _tenantId;
    public RiskDraft(Uuid tenantId, Uuid riskId, Uuid selectedCommandId = default)
        : base(riskId, new EventStreamAddress(tenantId.ToString(), Area, riskId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedCommandId);
        On<RiskDraftCreated>(Apply);
        On<RiskDraftRevised>(Apply);
    }
    public Uuid TenantId => _tenantId;
    public bool IsCreated => Header is not null;
    public Uuid ProgramId => Header?.ProgramId ?? Uuid.Empty;
    public long Revision => Header?.Revision ?? 0;
    public RiskDraftAuthorityHeader? Header { get; private set; }
    public ImmutableContentRef? CurrentContent { get; private set; }
    public long NativeSequence { get; private set; }
    public NativeAcceptance Acceptance { get; }
    public static string NormalizeIdentifier(string? identifier) => RiskDraftRules.NormalizeIdentifier(identifier);
    public static Uuid IdFor(Uuid tenant, Uuid program, string identifier) => RiskDraftRules.IdFor(tenant, program, identifier);

    public Result Append(DomainEvent value, RiskDraftRevisionView prepared, long sequence, ulong physicalPosition)
    {
        if (NativeSequence != sequence || CommittedStreamPosition != physicalPosition)
            return Failure("The risk draft changed during its immutable preparation.", true);
        if (value is not IRiskDraftFact fact || prepared is null || fact.Content is null || RiskDraftRules.Validate(prepared.Identifier, prepared.Content) is not null ||
            ContentDigest.OfJson(prepared.Content) != ContentDigest.OfJson(RiskDraftRules.Clean(prepared.Content)) || RiskDraftFactContent.Header(prepared) != fact.Header ||
            ContentDigest.OfJson(prepared) != fact.Content.Sha256)
            return Failure("The risk draft fact differs from its exact prepared content and authority.");
        try
        { Validate(value, fact); }
        catch (InvalidOperationException) { return Failure("The risk draft fact has an invalid native owner binding."); }
        RaiseEvent(value);
        return Result.Success;
    }
    void Apply(RiskDraftCreated fact) => ApplyFact(fact);
    void Apply(RiskDraftRevised fact) => ApplyFact(fact);
    void ApplyFact(DomainEvent value)
    {
        var fact = (IRiskDraftFact)value;
        Validate(value, fact);
        Header = fact.Header;
        CurrentContent = fact.Content;
        NativeSequence = fact.NativeSequence;
        Acceptance.Observe(value);
    }
    void Validate(DomainEvent value, IRiskDraftFact fact)
    {
        try
        { RiskDraftFactContent.ValidateNative(value); }
        catch (ImmutableContentIntegrityException failure) { throw new InvalidOperationException("The risk draft native fact has invalid authority.", failure); }
        var h = fact.Header;
        if (h.TenantId != _tenantId || h.RiskId != Id || h.Revision != Revision + 1 || fact.NativeSequence != NativeSequence + 1 ||
            value is RiskDraftCreated && Header is not null ||
            value is RiskDraftRevised && (Header is null || Header.ProgramId != h.ProgramId || Header.Identifier != h.Identifier))
            throw new InvalidOperationException("The risk draft native fact has another exact predecessor or owner cut.");
    }
    static Result Failure(string message, bool transient = false) => Result.Failure(new RequestError(RequestErrorKind.Conflict, message, transient));
}
