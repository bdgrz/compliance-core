using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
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
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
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
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Versioning.Models;
using Badger.Features.Versioning.Rules;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Events;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Aggregates;

/// <summary>
///     Owns one governed non-human identity (M0-D06): exactly one accountable owner, a person or a
///     team, an approved purpose, and a review date at most one year out. Groups and roles are
///     never owners.
/// </summary>
public sealed class ServiceIdentity : Aggregate
{
    static readonly string[] IdentityKinds = ["workload", "service", "automation", "bot", "integration", "shared_account"];
    static readonly string[] LifecycleStatuses = ["active", "disabled", "retired"];
    static readonly string[] OwnerKinds = ["person", "team"];

    readonly Uuid _tenantId;
    bool _created;
    bool _hasRetired;
    long _revision;
    ServiceIdentityTerms? _initialTerms;
    ServiceIdentityTerms? _terms;

    public bool IsCreated => _created;
    public long Revision => _revision;
    public string? OwnerKind => _terms?.OwnerKind;
    public Uuid OwnerId => _terms?.OwnerId ?? Uuid.Empty;

    public ServiceIdentity(Uuid tenantId, Uuid serviceIdentityId)
        : base(serviceIdentityId, new EventStreamAddress(tenantId.ToString(), "service-identities",
            serviceIdentityId.ToString()))
    {
        _tenantId = tenantId;
        On<ServiceIdentityRecorded>(ObserveRecorded);
        On<ServiceIdentityRevised>(ObserveRevised);
        On<ServiceIdentityOwnerChanged>(fact =>
        {
            RequireNamedFact(fact.TenantId, fact.ServiceIdentityId, fact.Revision);
            var current = _terms!;

            _terms = current with { OwnerKind = fact.OwnerKind, OwnerId = fact.OwnerId };
            _revision = fact.Revision;
        });
        On<ServiceIdentityPurposeChanged>(fact =>
        {
            RequireNamedFact(fact.TenantId, fact.ServiceIdentityId, fact.Revision);

            _terms = _terms! with { Purpose = fact.Purpose };
            _revision = fact.Revision;
        });
        On<ServiceIdentityReviewed>(fact =>
        {
            RequireNamedFact(fact.TenantId, fact.ServiceIdentityId, fact.Revision);
            var reviewedOn = DateOnly.FromDateTime(fact.ReviewedAt.UtcDateTime);

            _terms = _terms! with { ReviewBy = fact.NextReviewDate };
            _revision = fact.Revision;
        });
        On<ServiceIdentityDisabled>(fact =>
        {
            RequireNamedFact(fact.TenantId, fact.ServiceIdentityId, fact.Revision);
            var current = _terms!;

            _terms = current with { LifecycleStatus = "disabled" };
            _revision = fact.Revision;
        });
        On<ServiceIdentityEnabled>(fact =>
        {
            RequireNamedFact(fact.TenantId, fact.ServiceIdentityId, fact.Revision);
            var current = _terms!;

            _terms = current with { LifecycleStatus = "active" };
            _revision = fact.Revision;
        });
        On<ServiceIdentityRetired>(fact =>
        {
            RequireNamedFact(fact.TenantId, fact.ServiceIdentityId, fact.Revision);

            _terms = _terms! with { LifecycleStatus = "retired" };
            _hasRetired = true;
            _revision = fact.Revision;
        });
    }

    public Result<ServiceIdentityRegistration> Record(ServiceIdentityTerms terms, DateOnly today,
        ActorReference actor, DateTimeOffset changedAt)
    {
        if (_created && terms is { DisplayName: not null, Purpose: not null } &&
            _initialTerms == Clean(terms))
            return Result<ServiceIdentityRegistration>.Success(new ServiceIdentityRegistration(Id));
        var validation = Validate(terms, today);
        if (validation is not null)
            return Result<ServiceIdentityRegistration>.Failure(validation);
        if (_created)
            return Result<ServiceIdentityRegistration>.Failure(new RequestError(
                RequestErrorKind.Conflict,
                "The service identity already exists with different content."));
        RaiseEvent(new ServiceIdentityRecorded(_tenantId, Id, Clean(terms), actor, changedAt));
        return Result<ServiceIdentityRegistration>.Success(new ServiceIdentityRegistration(Id));
    }

    public CommandFailure? ChangeOwner(long expectedRevision, string ownerKind, Uuid ownerId,
        ActorReference actor, DateTimeOffset changedAt)
    {
        var refusal = RequireNamedChange(expectedRevision);
        if (refusal is not null)
            return refusal;
        var current = _terms!;
        if (!OwnerKinds.Contains(ownerKind) || ownerId == Uuid.Empty ||
            current.IdentityKind == "shared_account" && ownerKind != "person")
            return CommandFailure.InvalidContent("A service identity requires one accountable owner; a shared account requires a person.");
        if (current.OwnerKind == ownerKind && current.OwnerId == ownerId)
            return null;
        RaiseEvent(new ServiceIdentityOwnerChanged(_tenantId, Id, _revision + 1,
            current.OwnerKind, current.OwnerId, ownerKind, ownerId, actor, changedAt));
        return null;
    }

    public CommandFailure? ChangePurpose(long expectedRevision, string purpose,
        ActorReference actor, DateTimeOffset changedAt)
    {
        var refusal = RequireNamedChange(expectedRevision);
        if (refusal is not null)
            return refusal;
        if (string.IsNullOrWhiteSpace(purpose) || purpose.Trim().Length > 1000)
            return CommandFailure.InvalidContent("A service identity requires an approved purpose of at most 1000 characters.");
        var clean = purpose.Trim();
        if (_terms!.Purpose == clean)
            return null;
        RaiseEvent(new ServiceIdentityPurposeChanged(_tenantId, Id, _revision + 1, clean, actor, changedAt));
        return null;
    }

    public CommandFailure? Review(long expectedRevision, DateOnly nextReviewDate, string? notes,
        ActorReference actor, DateTimeOffset changedAt)
    {
        var refusal = RequireNamedChange(expectedRevision);
        if (refusal is not null)
            return refusal;
        var reviewedOn = DateOnly.FromDateTime(changedAt.UtcDateTime);
        if (nextReviewDate <= reviewedOn || nextReviewDate > reviewedOn.AddYears(1))
            return CommandFailure.InvalidContent("The next review date must be in the next year.");
        if (notes?.Trim().Length > 1000)
            return CommandFailure.InvalidContent("Review notes must be at most 1000 characters.");
        RaiseEvent(new ServiceIdentityReviewed(_tenantId, Id, _revision + 1, actor,
            string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(), nextReviewDate, changedAt));
        return null;
    }

    public CommandFailure? Disable(long expectedRevision, string? reason,
        ActorReference actor, DateTimeOffset changedAt)
    {
        var refusal = RequireNamedChange(expectedRevision);
        if (refusal is not null)
            return refusal;
        if (_terms!.LifecycleStatus != "active")
            return CommandFailure.StateConflict("Only an active service identity can be disabled.");
        if (reason is { Length: > 1000 })
            return CommandFailure.InvalidContent("The disable reason must be at most 1000 characters.");
        RaiseEvent(new ServiceIdentityDisabled(_tenantId, Id, _revision + 1, reason, actor, changedAt));
        return null;
    }

    public CommandFailure? Enable(long expectedRevision,
        ActorReference actor, DateTimeOffset changedAt)
    {
        var refusal = RequireNamedChange(expectedRevision);
        if (refusal is not null)
            return refusal;
        var current = _terms!;
        if (current.LifecycleStatus != "disabled")
            return CommandFailure.StateConflict("Only a disabled service identity can be enabled.");
        if (current.ExpiresOn is { } expiry && expiry <= DateOnly.FromDateTime(changedAt.UtcDateTime))
            return CommandFailure.InvalidContent("An expired service identity cannot be enabled.");
        RaiseEvent(new ServiceIdentityEnabled(_tenantId, Id, _revision + 1, actor, changedAt));
        return null;
    }

    public CommandFailure? Retire(long expectedRevision, string? reason,
        ActorReference actor, DateTimeOffset changedAt)
    {
        var refusal = RequireNamedChange(expectedRevision);
        if (refusal is not null)
            return refusal;
        if (reason is { Length: > 1000 })
            return CommandFailure.InvalidContent("The retirement reason must be at most 1000 characters.");
        RaiseEvent(new ServiceIdentityRetired(_tenantId, Id, _revision + 1, reason, actor, changedAt));
        return null;
    }

    CommandFailure? RequireNamedChange(long expectedRevision)
    {
        if (!_created)
            return CommandFailure.MissingRecord("The service identity was not found.");
        if (expectedRevision != _revision)
            return CommandFailure.ForVersion(VersionedRecordRules.StaleRevision("service identity", _revision));
        return _hasRetired
            ? CommandFailure.StateConflict("A retired service identity cannot be changed.")
            : null;
    }

    void RequireNamedFact(Uuid tenantId, Uuid identityId, long revision)
    {
        if (tenantId != _tenantId || identityId != Id || !_created || _hasRetired || revision != _revision + 1)
            throw new InvalidOperationException("A named service identity fact must follow its exact non-retired predecessor.");
    }

    static RequestError? Validate(ServiceIdentityTerms terms, DateOnly today)
    {
        static RequestError Invalid(string message) => new(RequestErrorKind.Validation, message);
        if (terms is null || string.IsNullOrWhiteSpace(terms.DisplayName) ||
            terms.DisplayName.Trim().Length > 200)
            return Invalid("A service identity requires a display name of at most 200 characters.");
        if (!IdentityKinds.Contains(terms.IdentityKind))
            return Invalid(
                "The identity kind must be workload, service, automation, bot, integration, or shared_account.");
        if (string.IsNullOrWhiteSpace(terms.Purpose) || terms.Purpose.Trim().Length > 1000)
            return Invalid("A service identity requires an approved purpose of at most 1000 characters.");
        if (terms.Environment is { } environment && environment.Trim().Length > 100)
            return Invalid("The environment must be at most 100 characters.");
        if (!LifecycleStatuses.Contains(terms.LifecycleStatus))
            return Invalid("The lifecycle status must be active, disabled, or retired.");
        if (!OwnerKinds.Contains(terms.OwnerKind) || terms.OwnerId == Uuid.Empty)
            return Invalid("A service identity requires exactly one accountable person or team owner.");
        if (terms.IdentityKind == "shared_account" && (terms.OwnerKind != "person" ||
            string.IsNullOrWhiteSpace(terms.SharedJustification) || terms.SharedJustification.Trim().Length > 1000))
            return Invalid("A shared account requires an accountable person and a justification of at most 1000 characters.");
        if (terms.ReviewBy > today.AddYears(1))
            return Invalid("The review date must be at most one year out.");
        if (terms.LifecycleStatus != "retired" && terms.ReviewBy <= today)
            return Invalid("The review date must be in the future.");
        if (terms.LifecycleStatus == "active" && terms.ExpiresOn is { } expiresOn &&
            expiresOn <= today)
            return Invalid("An active service identity cannot already be expired.");
        return null;
    }

    static ServiceIdentityTerms Clean(ServiceIdentityTerms terms) => terms with
    {
        DisplayName = terms.DisplayName.Trim(),
        Purpose = terms.Purpose.Trim(),
        Environment = string.IsNullOrWhiteSpace(terms.Environment) ? null : terms.Environment.Trim(),
        SharedJustification = string.IsNullOrWhiteSpace(terms.SharedJustification) ? null : terms.SharedJustification.Trim(),
    };

    void ObserveRecorded(ServiceIdentityRecorded fact)
    {

        var validation = Validate(fact.Terms, DateOnly.FromDateTime(fact.ChangedAt.UtcDateTime));

        _created = true;
        _revision = 1;
        _initialTerms = fact.Terms;
        _terms = fact.Terms;
        _hasRetired |= fact.Terms.LifecycleStatus == "retired";
    }

    void ObserveRevised(ServiceIdentityRevised fact)
    {

        var validation = Validate(fact.Terms, DateOnly.FromDateTime(fact.ChangedAt.UtcDateTime));

        _revision = fact.Revision;
        _terms = fact.Terms;
        _hasRetired |= fact.Terms.LifecycleStatus == "retired";
    }
}
