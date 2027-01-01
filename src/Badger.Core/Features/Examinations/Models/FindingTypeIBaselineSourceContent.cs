using Cntryl.Portia;
using Badger.Features.Examinations.History;
namespace Badger.Features.Examinations.Models;

sealed record FindingTypeIBaselineSourceContent(
    DateOnly AsOf,
    Uuid TenantId,
    Uuid ProgramId,
    Uuid FindingId,
    long Revision,
    IReadOnlyList<FindingTypeIBaselineSourceEvent> History);
