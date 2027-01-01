using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Projections;

/// <summary>Explicit complete verified gap history outside its bounded command owner.</summary>
public sealed class ProviderGapSnapshot(ProviderAssuranceGap owner, IReadOnlyList<DomainEvent> facts)
{
    public ProviderAssuranceGap Owner { get; } = owner;
    public IReadOnlyList<DomainEvent> Facts { get; } = facts;
    public IReadOnlyList<ProviderCoverageGapRiskAcceptanceAdmitted> Admissions { get; } =
        [.. facts.OfType<ProviderCoverageGapRiskAcceptanceAdmitted>()];
    public ProviderCoverageGapRiskAcceptanceAdmitted? AdmissionOf(Uuid linkId) =>
        Admissions.SingleOrDefault(value => value.Operation.LogicalId == linkId);
    public EventStreamAddress Stream => Owner.Stream;
    public Uuid ProviderId => Owner.ProviderId;
    public Uuid GapId => Owner.GapId;
    public bool Exists => Owner.Exists;
    public bool IsOpen => Owner.IsOpen;
    public long Revision => Owner.Revision;
    public ProviderCoverageGapRecorded? Recorded => Owner.Recorded;
    public ProviderCoverageGapClosed? Closed => Owner.Closed;
}
