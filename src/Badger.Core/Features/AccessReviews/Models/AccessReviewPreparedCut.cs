using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Remediation.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Models;

/// <summary>The exact native Access owner authority used to prepare one immutable result.</summary>
sealed record AccessReviewPreparedCut(EventStreamAddress Stream, ulong Version, ulong Position, string Digest)
{
    public static AccessReviewPreparedCut Capture(Aggregate owner) => owner switch
    {
        AccessExpectation expectation => new(expectation.Stream, expectation.Version, expectation.CommittedStreamPosition,
            expectation.ReplayCut.Digest),
        AccessReviewCampaign campaign => new(campaign.Stream, campaign.Version, campaign.CommittedStreamPosition,
            campaign.ReplayCut.Digest),
        AccessReviewItem item => new(item.Stream, item.Version, item.CommittedStreamPosition, item.ReplayCut.Digest),
        _ => throw new ArgumentException("The native cut is not an Access owner.", nameof(owner)),
    };
    public bool Matches(Aggregate owner) => this == Capture(owner);
    public static Result Changed() => Result.Failure(new RequestError(RequestErrorKind.Conflict,
        "The access review authority changed while immutable content was prepared.", true));
}
