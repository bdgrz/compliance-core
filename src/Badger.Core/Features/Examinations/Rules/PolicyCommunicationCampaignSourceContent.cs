using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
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
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.PolicyDistribution.Events;
using Badger.Features.PolicyDistribution.Models;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Examinations.Rules;

/// <summary>
///     The complete point-in-time content of a campaign for a Type I baseline. The teams, the frozen audience, every
///     amendment's items and the closing totals are the expanded originals of the manifests the campaign facts
///     reference, so the digest commits to all of them.
/// </summary>
sealed record PolicyCommunicationCampaignSourceContent(DateOnly AsOf,
    PolicyCampaignLaunched Launch, IReadOnlyList<string> AudienceTeams, int FrozenAudienceBatchCount,
    IReadOnlyList<CampaignAudienceEntry> FrozenAudience,
    IReadOnlyList<PolicyCommunicationAudienceAmendment> AudienceAmendments,
    IReadOnlyList<PolicyAcknowledgementRecorded> Acknowledgements,
    IReadOnlyList<TrainingCompletionRecorded> Completions,
    IReadOnlyList<CampaignWaiverApproved> Waivers, PolicyCampaignClosed? Closure,
    CampaignTotalsView? ClosingTotals);

/// <summary>One reconciliation fact with the complete list of amendments its manifest holds.</summary>
sealed record PolicyCommunicationAudienceAmendment(PolicyCampaignAudienceAmended Fact,
    IReadOnlyList<CampaignAudienceAmendment> Items);
