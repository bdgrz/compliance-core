using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Examinations.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     The frozen launch of a campaign read from its launch fact and verified content: the instructions, deadline,
///     reviewers and every item exactly as launched.
/// </summary>
public sealed record AccessReviewLaunch(Uuid CampaignId, string Name, string Instructions, DateTimeOffset Deadline,
    Uuid SnapshotId, string ContentSha256, IReadOnlyList<AccessReviewerView> Reviewers,
    IReadOnlyList<AccessReviewItemView> Items, ActorReference LaunchedBy, DateTimeOffset LaunchedAt,
    Uuid? ProgramId, Uuid? RemediationOwnerMemberId);
