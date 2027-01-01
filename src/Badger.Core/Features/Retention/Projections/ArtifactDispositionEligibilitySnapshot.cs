using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Retention.Models;
namespace Badger.Features.Retention.Projections;

/// <summary>Current retention, hold, reliance, and storage facts required for disposition.</summary>
public sealed record ArtifactDispositionEligibilitySnapshot(
    ArtifactRetentionSource Source,
    ulong Position,
    long ContentLength,
    string ArtifactState,
    string? StateReason,
    long HandlingPolicyRevision,
    string HandlingClass,
    bool RetentionBasisRecorded,
    string RetentionPolicy,
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    DateOnly RetainsThrough,
    DateOnly AsOf,
    IReadOnlyList<Uuid> ActiveHoldIds,
    IReadOnlyList<Uuid> HistoricalRelianceIds,
    bool StorageDispositionReady);
