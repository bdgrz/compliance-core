using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Versioning.Services;
using Badger.Features.Work.Rules;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.PolicyDistribution.Commands;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.PolicyDistribution.Aggregates;

/// <summary>
///     One training requirement, keyed by its stable requirement id: an immutable normalized identifier and a
///     sequential line of immutable content versions. The logical version counts the defined versions, so the
///     original creation stays recognizable after any number of revisions. The program catalog is a projection.
/// </summary>
public sealed class TrainingRequirement : Aggregate
{
    /// <summary>Stream area of every training requirement (the realm is the tenant).</summary>
    public const string Area = "training-requirements";

    /// <summary>The M0-D12 cadence every requirement carries.</summary>
    public const string Cadence = "hire_within_30_days_then_annual";

    readonly Uuid _tenantId;
    TrainingRequirementDefined? _latest;

    /// <summary>Opens the requirement with a known id, selecting the logical operation to resolve.</summary>
    public TrainingRequirement(Uuid tenantId, Uuid requirementId, Uuid selectedLogicalId = default)
        : base(requirementId, new EventStreamAddress(tenantId.ToString(), Area, requirementId.ToString()))
    {
        _tenantId = tenantId;
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<TrainingRequirementDefined>(Apply);
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>True once the first version was defined.</summary>
    public bool IsDefined => _latest is not null;

    /// <summary>The program of the requirement, once defined.</summary>
    public Uuid ProgramId => _latest?.ProgramId ?? Uuid.Empty;

    /// <summary>The immutable normalized identifier, once defined.</summary>
    public string Identifier => _latest?.Identifier ?? string.Empty;

    /// <summary>The logical version: the number of defined versions.</summary>
    public long CurrentVersion => _latest?.Version ?? 0;

    /// <summary>The latest defined version fact, once defined.</summary>
    public TrainingRequirementDefined? Latest => _latest;

    /// <summary>Checks the creation guards without raising anything.</summary>
    public Result PrepareDefine() => IsDefined
        ? Result.Failure(new RequestError(RequestErrorKind.Conflict, "The training requirement identifier already exists."))
        : Result.Success;

    /// <summary>Checks the revision guards without raising anything.</summary>
    public Result PrepareRevise(long expectedVersion)
    {
        if (!IsDefined)
            return Result.Failure(new RequestError(RequestErrorKind.NotFound, "The training requirement was not found."));
        return expectedVersion == CurrentVersion
            ? Result.Success
            : Result.Failure(VersionedRecordRules.StaleRevision("training requirement", CurrentVersion).ToRequestError());
    }

    /// <summary>Defines the first version as the root native fact of its operation.</summary>
    public Result Define(OperationProvenance operation, Uuid programId, string normalizedIdentifier,
        ImmutableContentRef content, string contentSha256, ActorReference actor, DateTimeOffset changedAt,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.LogicalId != Id)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A definition is the root operation of its own requirement."));
        if (!TrainingRequirementIdentity.IsValidIdentifier(normalizedIdentifier) ||
            TrainingRequirementIdentity.NormalizeIdentifier(normalizedIdentifier) != normalizedIdentifier ||
            TrainingRequirementIdentity.IdFor(_tenantId, programId, normalizedIdentifier) != Id)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "The requirement id is derived from its tenant, program and normalized identifier."));
        var prepared = PrepareDefine();
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TrainingRequirementDefined(_tenantId, programId, Id, normalizedIdentifier, 1, content,
            contentSha256, operation.LogicalId, actor, changedAt, operation, firstResponse, operationResult));
        return Result.Success;
    }

    /// <summary>Defines the next version as the root native fact of its operation.</summary>
    public Result Revise(OperationProvenance operation, ImmutableContentRef content, string contentSha256,
        ActorReference actor, DateTimeOffset changedAt, ImmutableContentRef firstResponse,
        ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A revision is a root operation of its own requirement with an expected version."));
        var prepared = PrepareRevise((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new TrainingRequirementDefined(_tenantId, ProgramId, Id, Identifier, CurrentVersion + 1,
            content, contentSha256, operation.LogicalId, actor, changedAt, operation, firstResponse,
            operationResult));
        return Result.Success;
    }

    void Apply(TrainingRequirementDefined ev)
    {
        Acceptance.Observe(ev);
        var first = _latest is null;

        _latest = ev;
    }
}
