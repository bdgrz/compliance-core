using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.PolicyDistribution.Aggregates;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
namespace Badger.Features.PolicyDistribution.Projections;

/// <summary>Explicit verified native history and current read composition outside the campaign command owner.</summary>
public sealed class PolicyCampaignSnapshot(PolicyDistributionCampaign owner, IReadOnlyList<DomainEvent> facts)
{
    public PolicyDistributionCampaign Owner { get; } = owner;
    public IReadOnlyList<DomainEvent> Facts { get; } = facts;
    public IReadOnlyList<PolicyCampaignAudienceAmended> Amendments { get; } = [.. facts.OfType<PolicyCampaignAudienceAmended>()];
    public IReadOnlyList<PolicyParticipantResultAdmitted> Admitted { get; } = [.. facts.OfType<PolicyParticipantResultAdmitted>()];
    public Uuid Id => Owner.Id;
    public Uuid TenantId => Owner.TenantId;
    public EventStreamAddress Stream => Owner.Stream;
    public ulong Version => Owner.Version;
    public ulong CommittedStreamPosition => Owner.CommittedStreamPosition;
    public NativeAcceptance Acceptance => Owner.Acceptance;
    public bool IsLaunched => Owner.IsLaunched;
    public bool IsClosed => Owner.IsClosed;
    public bool IsSealed => Owner.IsSealed;
    public Uuid LatestRosterSnapshotId => Owner.LatestRosterSnapshotId;
    public long Revision => Owner.Revision;
    public long Generation => Owner.Generation;
    public long Reconciliations => Owner.Reconciliations;
    public Uuid ProgramId => Owner.ProgramId;
    public Uuid OwnerMemberId => Owner.OwnerMemberId;
    public DateTimeOffset LaunchedAt => Owner.LaunchedAt;
    public CampaignSubject? Subject => Owner.Subject;
    public PolicyCampaignLaunched? Launch => Owner.Launch;
    public PolicyCampaignAudienceFrozen? Frozen => Owner.Frozen;
    public PolicyCampaignClosureAccepted? PendingClosure => Owner.PendingClosure;
    public PolicyCampaignClosed? Closing => Owner.Closing;
    public bool HasReconciled(Uuid snapshotId) => Launch?.RosterSnapshotId == snapshotId ||
        Amendments.Any(value => value.RosterSnapshotId == snapshotId);
    public PolicyParticipantResultAdmitted? AdmittedFor(Uuid rootOperationId) =>
        Admitted.SingleOrDefault(value => value.Operation.RootOperationId == rootOperationId);
    public IReadOnlyList<PolicyCampaignWorkforceAudienceAmended> WorkforceAmendments { get; } =
        [.. facts.OfType<PolicyCampaignWorkforceAudienceAmended>()];
    public IReadOnlyList<PolicyParticipantResultAdmitted> AdmittedFor(EventStreamAddress participant) =>
        [.. Admitted.Where(value => value.Operation.AffectedOwner == participant)];
    public PolicyCampaignClosureAccepted? ClosureFor(Uuid rootOperationId) => Facts.OfType<PolicyCampaignClosureAccepted>()
        .SingleOrDefault(value => value.Operation.RootOperationId == rootOperationId);
    public PolicyCampaignClosureCanceled? CanceledFor(Uuid rootOperationId) => Facts.OfType<PolicyCampaignClosureCanceled>()
        .SingleOrDefault(value => value.Operation.RootOperationId == rootOperationId);
}
