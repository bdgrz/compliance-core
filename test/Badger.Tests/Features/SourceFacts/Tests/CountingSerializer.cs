using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Tests.Features.AccessControl.Tests;
using Badger.Tests.Features.AuditPackages.Tests;
using Badger.Tests.Features.Evaluations.Tests;
using Badger.Tests.Features.SystemDescription.Tests;
using Badger.Tests.Features.Tenants.Tests;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Tests.Features.SourceFacts.Tests;

/// <summary>Counts deserialization calls so tests can prove foreign content is never materialized.</summary>
sealed class CountingSerializer(IDomainEventSerializer inner) : IDomainEventSerializer
{
    public int Deserializations { get; private set; }

    public ReadOnlyMemory<byte> Serialize(DomainEvent ev) => inner.Serialize(ev);

    public DomainEvent Deserialize(ReadOnlyMemory<byte> data)
    {
        Deserializations++;
        return inner.Deserialize(data);
    }
}
