using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Kernel.Services;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Responsibilities.Models;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Projections;
using Badger.Features.Risks.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.Risks.Aggregates;
using Badger.Features.Risks.Events;
using Badger.Features.Risks.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Risks.Readers;

/// <summary>Authoritative current and immutable history reads at the owner's exact physical cut.</summary>
public sealed class RiskMethodReader(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content)
{
    public async Task<RiskMethodVersionView?> CurrentAsync(Uuid tenant, Uuid program, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new RiskMethod(tenant, program), ct).ConfigureAwait(false);
        return owner.Latest is { } fact ? await RiskMethodContent.ReadAsync(content, fact, ct).ConfigureAwait(false) : null;
    }

    public async Task<RiskMethodReadSnapshot> ReadAsync(Uuid tenant, Uuid program, CancellationToken ct = default)
    {
        var owner = await reader.HydrateAsync(new RiskMethod(tenant, program), ct).ConfigureAwait(false);
        var facts = (await NativeOwnerHistory.ReadAsync<DomainEvent>(events, owner, ct).ConfigureAwait(false))
            .OfType<RiskMethodVersionPublished>().ToArray();
        if (facts.Length != owner.PublishedVersion || facts.Length > 0 &&
            (owner.Latest is not { } latest || ContentDigest.OfJson(facts[^1]) != ContentDigest.OfJson(latest)))
            throw new ImmutableContentIntegrityException("The method history differs from its exact hydrated current cut.");
        var versions = new List<RiskMethodVersionView>(facts.Length);
        foreach (var fact in facts)
        {
            if (fact.TenantId != tenant || fact.ProgramId != program || fact.PublishedVersion != versions.Count + 1)
                throw new ImmutableContentIntegrityException("The method history has another scope or sequential version.");
            versions.Add(await RiskMethodContent.ReadAsync(content, fact, ct).ConfigureAwait(false));
        }
        return new RiskMethodReadSnapshot(versions.AsReadOnly(), facts);
    }
}
