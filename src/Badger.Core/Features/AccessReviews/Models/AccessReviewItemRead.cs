using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Projections;
using Badger.Features.AccessReviews.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Aggregates;
namespace Badger.Features.AccessReviews.Models;

/// <summary>A campaign stream and one item of it, with the item's frozen view and folded state when the campaign has the item.</summary>
public sealed record AccessReviewItemRead(AccessReviewCampaign Campaign, AccessReviewItem Item,
    AccessReviewItemView? Frozen, AccessReviewItemState? State, AccessReviewItemHistorySnapshot? History = null);
