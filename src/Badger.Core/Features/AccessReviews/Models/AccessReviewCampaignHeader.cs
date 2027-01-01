using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The frozen instructions and deadline of a launched campaign.</summary>
public sealed record AccessReviewCampaignHeader(Uuid CampaignId, string Name, string Instructions,
    DateTimeOffset Deadline, Uuid? ProgramId = null, Uuid? RemediationOwnerMemberId = null);
