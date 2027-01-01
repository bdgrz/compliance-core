using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.Examinations.Models;

sealed record AccessReviewCampaignSourceContent(DateOnly AsOf,
    IReadOnlyList<AccessReviewCampaignSourceEvent> Events);

sealed record AccessReviewCampaignSourceEvent(Uuid EventId, ulong AggregateVersion,
    DateTimeOffset RecordedAt, string Kind, JsonElement Content);

/// <summary>The completion fact of a campaign with its final snapshot reference resolved from verified content.</summary>
sealed record AccessReviewCampaignCompletionSource(long Revision, AccessReviewCampaignCompletionView Completion);

/// <summary>The decisions an item fact recorded, resolved from verified content.</summary>
sealed record AccessReviewItemDecisionsSource(Uuid ItemId, long Revision, IReadOnlyList<AccessDecisionView> Decisions);

/// <summary>The provider change an item fact recorded, resolved from verified content.</summary>
sealed record AccessReviewItemChangeSource(Uuid ItemId, long Revision, AccessRemediationChangeView Change);

/// <summary>The verification an item fact recorded, resolved from verified content.</summary>
sealed record AccessReviewItemVerificationSource(Uuid ItemId, long Revision,
    AccessRemediationVerificationView Verification);

/// <summary>The exception an item fact recorded, resolved from verified content.</summary>
sealed record AccessReviewItemExceptionSource(Uuid ItemId, long Revision, AccessRemediationExceptionView Exception);

/// <summary>The reassignment an item fact recorded, resolved from verified content.</summary>
sealed record AccessReviewItemReassignmentSource(Uuid ItemId, long Revision,
    AccessReviewResponsibilityReassignmentView Reassignment);
