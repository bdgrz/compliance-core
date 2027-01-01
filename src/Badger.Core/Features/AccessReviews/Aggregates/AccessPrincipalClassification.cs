using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Commands;
using Badger.Features.AccessReviews.Events;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Aggregates;

/// <summary>
///     The classification decision history of one accepted principal, keyed by the population and the exact ordinal
///     provider subject id. Its logical revision is the contiguous number of decisions of this principal only, so two
///     principals never contend. The complete decision of each fact is verified immutable content; the rules over
///     it are decided by the caller and re-checked here against the revision. Classification never changes the
///     accepted raw population.
/// </summary>
public sealed class AccessPrincipalClassification : Aggregate
{
    /// <summary>Stream area of every principal classification (the realm is the tenant).</summary>
    public const string Area = "access-principal-classifications";

    /// <summary>The identity owner type of a principal classification.</summary>
    public const string OwnerType = "AccessPrincipalClassification";

    readonly Uuid _tenantId;
    readonly Uuid _populationId;
    readonly string _providerSubjectId;
    AccessPrincipalClassified? _latest;
    long _revision;

    /// <summary>Opens the classification of one principal, selecting the logical operation to resolve.</summary>
    public AccessPrincipalClassification(Uuid tenantId, Uuid populationId, string providerSubjectId,
        Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, populationId, providerSubjectId),
            new EventStreamAddress(tenantId.ToString(), Area,
                IdentityOf(tenantId, populationId, providerSubjectId).ToString()))
    {
        (_tenantId, _populationId, _providerSubjectId) = (tenantId, populationId, providerSubjectId);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<AccessPrincipalClassified>(Apply);
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The population this principal belongs to.</summary>
    public Uuid PopulationId => _populationId;

    /// <summary>The exact provider subject id.</summary>
    public string ProviderSubjectId => _providerSubjectId;

    /// <summary>The logical revision: the number of decisions recorded for this principal.</summary>
    public long Revision => _revision;

    /// <summary>The latest immutable decision fact; full history belongs to read composition.</summary>
    public AccessPrincipalClassified? Latest => _latest;

    /// <summary>The identity of one principal's classification, exact and ordinal in the provider subject id.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid populationId, string providerSubjectId)
    {
        ArgumentNullException.ThrowIfNull(providerSubjectId);
        return AggregateIdentity.Create(OwnerType, tenantId, populationId, providerSubjectId);
    }

    /// <summary>Checks the classification guard without raising anything.</summary>
    public Result PrepareClassify(long expectedRevision) => expectedRevision == Revision
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict,
            $"The principal has {Revision} classification decisions; expected {expectedRevision}."));

    /// <summary>Records a decision as the root native fact of its operation.</summary>
    public Result Classify(OperationProvenance operation, ImmutableContentRef decisionContent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(decisionContent);
        ArgumentNullException.ThrowIfNull(firstResponse);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (_tenantId == Uuid.Empty || _populationId == Uuid.Empty || string.IsNullOrWhiteSpace(_providerSubjectId))
            return AccessReviewOperation.Failure(RequestErrorKind.Validation,
                "A classification names a tenant, an accepted population and a provider subject.");
        if (operation.Owner != Stream || operation.OriginalExpectedRevision is not { } expected ||
            !NativeOwnerHistory.IsOwnRoot(this, operation, nameof(ClassifyAccessPrincipal), expected))
            return AccessReviewOperation.Failure(RequestErrorKind.Validation,
                "A classification is a root operation of its own principal with an expected revision.");
        var prepared = PrepareClassify((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new AccessPrincipalClassified(_tenantId, _populationId, _providerSubjectId, decisionContent,
            operation, firstResponse, operationResult));
        return Result.Success;
    }

    void Apply(AccessPrincipalClassified ev)
    {
        Acceptance.Observe(ev);

        _revision++;
        _latest = ev;
    }
}
