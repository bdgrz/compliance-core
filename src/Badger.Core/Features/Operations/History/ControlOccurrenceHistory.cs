using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
namespace Badger.Features.Operations.History;

/// <summary>Verified immutable history at a compact command owner's exact hydrated native and physical cut.</summary>
public static class ControlOccurrenceHistory
{
    /// <summary>Reads complete history outside command authority, including audit-aware physical accounting.</summary>
    public static async Task<IReadOnlyList<DomainEvent>> ReadAsync(IDomainEventReader events, ControlOccurrence owner,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var facts = await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false);
        if (facts.Count != owner.Revision || facts.Count > 0 && (owner.Latest is null ||
            ContentDigest.Sha256(facts[^1], facts[^1].GetType()) !=
            ContentDigest.Sha256(owner.Latest, owner.Latest.GetType())))
            throw new ImmutableContentIntegrityException("The operating history differs from its exact hydrated command cut.");
        var logicalIds = new HashSet<Uuid>();
        for (var index = 0; index < facts.Count; index++)
        {
            if (facts[index] is not INativeOperationFact native || native.Operation.LogicalId == Uuid.Empty ||
                native.Operation.Owner != owner.Stream || !logicalIds.Add(native.Operation.LogicalId))
                throw new ImmutableContentIntegrityException("The operating history repeats an operation or names another exact owner.");
            var valid = facts[index] switch
            {
                ControlOccurrenceOpened fact => fact.TenantId == owner.TenantId && fact.ProgramId == owner.ProgramId && fact.ControlId == owner.ControlId && fact.Revision == index + 1 && fact.OccurrenceId == owner.Id,
                ControlOccurrenceAttested fact => fact.TenantId == owner.TenantId && fact.ProgramId == owner.ProgramId && fact.ControlId == owner.ControlId && fact.Revision == index + 1 && fact.OccurrenceId == owner.Id,
                ControlOccurrenceCancelled fact => fact.TenantId == owner.TenantId && fact.ProgramId == owner.ProgramId && fact.ControlId == owner.ControlId && fact.Revision == index + 1 && fact.OccurrenceId == owner.Id,
                ControlOccurrenceReviewed fact => fact.TenantId == owner.TenantId && fact.ProgramId == owner.ProgramId && fact.ControlId == owner.ControlId && fact.Revision == index + 1 && fact.OccurrenceId == owner.Id,
                _ => false,
            };
            if (!valid)
                throw new ImmutableContentIntegrityException("The operating history contains another tenant, program, control or predecessor.");
        }
        return facts;
    }
}
