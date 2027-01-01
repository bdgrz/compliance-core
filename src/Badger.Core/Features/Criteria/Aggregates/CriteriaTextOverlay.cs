using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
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
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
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
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Criteria.Commands;
using Badger.Features.Criteria.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Criteria.Aggregates;

/// <summary>
///     The licensed text overlay of one criterion of one edition in one tenant: a sequential revision line. Its
///     identity derives from the tenant, the edition and the catalog's canonical criterion identifier only, so
///     different criteria never share a stream and edition text is never touched. Every revision references the
///     complete supplied content as verified immutable content; the revision counts the facts of this line.
/// </summary>
public sealed class CriteriaTextOverlay : Aggregate
{
    /// <summary>Stream area of every criteria text overlay (the realm is the tenant).</summary>
    public const string Area = "criteria-text-overlays";

    /// <summary>Schema of the supplied content a revision references.</summary>
    public const string ContentSchema = "CriteriaTextOverlayEntryRevised.OverlayContent.v1";

    /// <summary>Schema of the registration a revision returns.</summary>
    public const string RegistrationSchema = "CriteriaTextOverlay.Registration.v1";

    readonly Uuid _tenantId;
    readonly Uuid _editionId;
    readonly string _identifier;
    CriteriaTextOverlayEntryRevised? _latest;

    /// <summary>Opens the overlay line of one criterion, selecting the logical operation to resolve.</summary>
    public CriteriaTextOverlay(Uuid tenantId, Uuid editionId, string identifier, Uuid selectedLogicalId = default)
        : base(IdentityOf(tenantId, editionId, identifier),
            new EventStreamAddress(tenantId.ToString(), Area, IdentityOf(tenantId, editionId, identifier).ToString()))
    {
        (_tenantId, _editionId, _identifier) = (tenantId, editionId, identifier);
        Acceptance = new NativeAcceptance(selectedLogicalId);
        On<CriteriaTextOverlayEntryRevised>(Apply);
    }

    /// <summary>Acceptance of the logical operation this hydration was selected for.</summary>
    public NativeAcceptance Acceptance { get; }

    /// <summary>The revision of the latest fact; 0 before the first set.</summary>
    public long Revision => _latest?.Revision ?? 0;

    /// <summary>The latest revision fact, once set.</summary>
    public CriteriaTextOverlayEntryRevised? Latest => _latest;

    /// <summary>The identity of the overlay of one criterion.</summary>
    public static Uuid IdentityOf(Uuid tenantId, Uuid editionId, string identifier) =>
        AggregateIdentity.Create("CriteriaTextOverlay", tenantId, editionId, identifier);

    /// <summary>Checks the revision guard without raising anything.</summary>
    public Result PrepareSet(long expectedRevision) => expectedRevision == Revision
        ? Result.Success
        : Result.Failure(new RequestError(RequestErrorKind.Conflict,
            $"Reload the overlay before revising. Current revision: {Revision}."));

    /// <summary>Appends the next revision as the root native fact of its operation.</summary>
    public Result Set(OperationProvenance operation, ImmutableContentRef overlayContent,
        ImmutableContentRef firstResponse, ImmutableContentRef operationResult)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(overlayContent);
        ArgumentNullException.ThrowIfNull(firstResponse);
        ArgumentNullException.ThrowIfNull(operationResult);
        if (operation.OriginalExpectedRevision is not { } expected ||
            !NativeOwnerHistory.IsOwnRoot(this, operation, nameof(SetCriteriaTextOverlay), expected))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "An overlay revision is a root operation of its own overlay with an expected revision."));
        var prepared = PrepareSet((long)expected);
        if (!prepared.IsSuccess)
            return prepared;
        RaiseEvent(new CriteriaTextOverlayEntryRevised(_tenantId, _editionId, _identifier, Revision + 1,
            overlayContent, operation, firstResponse, operationResult));
        return Result.Success;
    }

    void Apply(CriteriaTextOverlayEntryRevised ev)
    {
        Acceptance.Observe(ev);

        _latest = ev;
    }
}
