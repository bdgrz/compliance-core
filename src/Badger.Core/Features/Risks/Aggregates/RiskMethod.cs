using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Risks.Events;
namespace Badger.Features.Risks.Aggregates;

/// <summary>Bounded command authority for one program's immutable publication line.</summary>
public sealed class RiskMethod : Aggregate
{
    public const string Area = "risk-methods";
    public const string QualitativeFiveByFive = "qualitative_5x5";
    public const string AnnualReassessment = "P1Y";
    readonly Uuid _tenant;
    readonly Uuid _program;

    public RiskMethod(Uuid tenantId, Uuid programId, Uuid selectedLogicalId = default)
        : base(IdFor(tenantId, programId), new EventStreamAddress(tenantId.ToString(), Area, IdFor(tenantId, programId).ToString()))
    {
        (_tenant, _program) = (tenantId, programId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<RiskMethodVersionPublished>(ApplyFact);
    }

    public NativeAcceptance Acceptance { get; }
    public RiskMethodVersionPublished? Latest { get; private set; }
    public long PublishedVersion => Latest?.PublishedVersion ?? 0;
    public static Uuid IdFor(Uuid tenantId, Uuid programId) => Uuid.CreateVersion5(tenantId, $"risk-method:{programId}");

    public Result PreparePublish(long expectedVersion) => expectedVersion == PublishedVersion && expectedVersion < long.MaxValue
        ? Result.Success : Result.Failure(new RequestError(RequestErrorKind.Conflict,
            $"Reload the risk method before publishing. Current version: {PublishedVersion}."));

    public Result Append(OperationProvenance operation, ImmutableContentRef version, ImmutableContentRef first,
        ImmutableContentRef result)
    {
        if (operation.OriginalExpectedRevision is not { } expected || expected > long.MaxValue)
            return Result.Failure(new RequestError(RequestErrorKind.Validation, "A method publication requires its original version gate."));
        var prepared = PreparePublish((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new RiskMethodVersionPublished(_tenant, _program, PublishedVersion + 1, version, operation, first, result));
        return Result.Success;
    }

    void ApplyFact(RiskMethodVersionPublished fact)
    {

        Acceptance.Observe(fact);
        Latest = fact;
    }
}
