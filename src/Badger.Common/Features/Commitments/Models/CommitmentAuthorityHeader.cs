using Cntryl.Portia;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Commitments.Models;

public sealed record CommitmentAuthorityHeader(Uuid TenantId, Uuid ProgramId, Uuid DraftId, Uuid ServiceId,
    Uuid? ProviderId, string Kind, string Identifier, long Revision, bool IsCreated, bool IsRetired,
    string SourceReference, long EffectiveVersionCount, long? LatestEffectiveRevision, DateOnly? LatestEffectiveFrom,
    Uuid? AcceptedReviewDecisionId, Uuid? AcceptedReviewerMemberId, DateOnly? RetiredEffectiveOn, ImmutableContentRef Content);
