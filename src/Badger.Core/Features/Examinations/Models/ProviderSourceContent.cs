using Cntryl.Portia;
using Badger.Features.Examinations.History;
namespace Badger.Features.Examinations.Models;

sealed record ProviderSourceContent(DateOnly AsOf, Uuid ProgramId,
    IReadOnlyList<ProviderSourceEvent> Events);
