using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
namespace Badger.Features.Operations.Models;

/// <summary>
///     The coverage of one period's recurring occurrences: the canonical ids that were selected, those whose
///     materialization is proven, those selected but not materialized, and the period's expected recurring occurrences
///     that no generation selected. Close requires both missing lists to be empty.
/// </summary>
public sealed record TypeIIOccurrenceCoverageProof(IReadOnlyList<Uuid> Selected, IReadOnlyList<Uuid> Materialized,
    IReadOnlyList<Uuid> NotMaterialized, IReadOnlyList<Uuid> NotSelected)
{
    /// <summary>True only when every expected recurring occurrence is selected and every selected one is materialized.</summary>
    public bool IsComplete => NotMaterialized.Count == 0 && NotSelected.Count == 0;
}
