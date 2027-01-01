using Cntryl.Portia;
using Badger.Features.Responsibilities.Models;
namespace Badger.Features.Work.Models;

public sealed record BoundaryDecisionWorkState(Uuid TenantId, Uuid ProgramId,
    Uuid BoundaryId, long SourceRevision, Uuid DraftVersionId, long DraftRevision,
    Uuid DraftAuthorMemberId, DateTimeOffset DraftChangedAt, string? LatestReviewOutcome,
    ResponsibilityAssignmentView[] Assignments);
