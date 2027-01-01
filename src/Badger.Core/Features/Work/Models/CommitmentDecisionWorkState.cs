using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Work.Models;

public sealed record CommitmentDecisionWorkState(Uuid TenantId, Uuid ProgramId, Uuid DraftId,
    string Identifier, long SourceRevision, long? LatestEffectiveRevision,
    Uuid? AcceptedReviewDecisionId, Uuid? AcceptedReviewerMemberId,
    Uuid[] PendingAuthorMemberIds, DateTimeOffset DraftChangedAt,
    ResponsibilityAssignmentView[] Assignments);
