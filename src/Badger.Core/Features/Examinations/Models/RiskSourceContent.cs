using Cntryl.Portia;
using Badger.Features.Examinations.History;
namespace Badger.Features.Examinations.Models;

sealed record RiskSourceContent(DateOnly AsOf, Uuid ProgramId,
    IReadOnlyList<RiskSourceEvent> Events);
