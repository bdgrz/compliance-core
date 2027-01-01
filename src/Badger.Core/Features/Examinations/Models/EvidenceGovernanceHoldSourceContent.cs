using Cntryl.Portia;
using Badger.Features.Examinations.History;
namespace Badger.Features.Examinations.Models;

sealed record EvidenceGovernanceHoldSourceContent(DateOnly AsOf, Uuid EngagementId,
    Uuid HoldId, IReadOnlyList<EvidenceGovernanceSourceEvent> History);
