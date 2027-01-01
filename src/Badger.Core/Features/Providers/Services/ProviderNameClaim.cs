using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.NamedRecords.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Events;
using Badger.Features.Providers.Aggregates;
using Badger.Features.NamedRecords.Services;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Providers.Services;

/// <summary>
///     The authoritative unique reservation of one normalized governed provider name within a tenant. Its identity
///     is the typed UUIDv5 of the owner type, the tenant and the normalized name.
/// </summary>
public sealed class ProviderNameClaim : NameClaim
{
    readonly Uuid _tenantId;

    /// <summary>Owner type that seeds the identity.</summary>
    public const string OwnerType = "ProviderNameClaim";

    /// <summary>Stream area of the provider name claims.</summary>
    public const string Area = "provider-name-claims";

    /// <summary>Opens the claim of a normalized name.</summary>
    public ProviderNameClaim(Uuid tenantId, string normalizedName, Uuid selectedLogicalId = default)
        : this(tenantId, AddressOf(tenantId, normalizedName), selectedLogicalId)
    {
    }

    /// <summary>Opens the claim at a known stream.</summary>
    public ProviderNameClaim(Uuid tenantId, EventStreamAddress stream, Uuid selectedLogicalId = default)
        : base(Uuid.Parse(stream.Resource, System.Globalization.CultureInfo.InvariantCulture), stream,
            selectedLogicalId)
    {
        if (stream.Realm != tenantId.ToString() || stream.Area != Area)
            throw new ArgumentException("A provider name claim lives in its tenant's claim area.", nameof(stream));
        _tenantId = tenantId;
        On<ProviderNameClaimed>(ObserveProviderNameClaimed);
        On<ProviderNameReleased>(ObserveProviderNameReleased);
    }

    /// <summary>The claim stream of a normalized name.</summary>
    public static EventStreamAddress AddressOf(Uuid tenantId, string normalizedName)
    {
        ArgumentException.ThrowIfNullOrEmpty(normalizedName);
        if (!string.Equals(normalizedName, NameNormalization.Normalize(normalizedName), StringComparison.Ordinal))
            throw new ArgumentException("A provider name claim is addressed by the normalized name.", nameof(normalizedName));
        return new(tenantId.ToString(), Area, AggregateIdentity.Create(OwnerType, tenantId, normalizedName).ToString());
    }

    /// <inheritdoc />
    public override Result Claim(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent)
    {
        if (!IsProviderOwner(holder))
            return InvalidHolder();
        var checkedClaim = CheckClaim(operation, holder, generation);
        if (!checkedClaim.IsSuccess)
            return checkedClaim;
        RaiseEvent(new ProviderNameClaimed(holder, expectedRevision, generation, intent, null, operation, null, null));
        return Result.Success;
    }

    /// <inheritdoc />
    public override Result Release(OperationProvenance operation, EventStreamAddress holder, long expectedRevision,
        long generation, ImmutableContentRef intent)
    {
        if (!IsProviderOwner(holder))
            return InvalidHolder();
        var checkedRelease = CheckRelease(operation, holder, generation);
        if (!checkedRelease.IsSuccess)
            return checkedRelease;
        RaiseEvent(new ProviderNameReleased(holder, expectedRevision, generation, intent, null, operation, null, null));
        return Result.Success;
    }

    void ObserveProviderNameClaimed(ProviderNameClaimed fact) => ObserveClaimed(fact);

    void ObserveProviderNameReleased(ProviderNameReleased fact) => ObserveReleased(fact);

    bool IsProviderOwner(EventStreamAddress owner) =>
        owner is not null && owner.Realm == _tenantId.ToString() && owner.Area == Provider.Area &&
        Uuid.TryParse(owner.Resource, System.Globalization.CultureInfo.InvariantCulture, out var providerId) &&
        providerId != Uuid.Empty;

    static Result InvalidHolder() => Result.Failure(new RequestError(RequestErrorKind.Validation,
        "A provider name claim must belong to a provider in its tenant."));
}
