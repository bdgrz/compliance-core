using System.Text.RegularExpressions;
using Cntryl.Portia;
using Badger.Features.Readiness.Models;
using Badger.Features.Criteria.Models;
namespace Badger.Features.Criteria.Contracts;

public interface ICriteriaCatalog
{
    IReadOnlyList<CriteriaCatalogEdition> Editions { get; }
    CriteriaCatalogEdition? GetEdition(Uuid editionId);
    Criterion? GetEntry(Uuid editionId, string identifier);
    IReadOnlyList<Criterion> ListEntries(Uuid editionId, string? category, string? kind,
        string? parentIdentifier);
}
