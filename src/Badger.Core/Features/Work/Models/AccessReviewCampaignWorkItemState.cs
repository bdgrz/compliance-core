using Cntryl.Portia;
using Badger.Features.Providers.Handlers;
namespace Badger.Features.Work.Models;

public sealed record AccessReviewCampaignWorkItemState(Uuid TenantId, Uuid ProgramId,
    Uuid CampaignId, Uuid ItemId, long SourceRevision, DateOnly DueOn,
    DateTimeOffset LaunchedAt, bool IsCompleted, Uuid SystemInstanceId, IReadOnlyList<Uuid> SubjectMemberIds,
    bool Privileged,
    string? Decision, bool IsVerified, bool HasException, DateTimeOffset? ExceptionExpiresAt,
    Uuid? CurrentReviewerMemberId, Uuid? CurrentRemediationOwnerMemberId,
    bool HasProviderChange);
