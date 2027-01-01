using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AuditPopulations.Aggregates;
namespace Badger.Features.AuditPopulations.Models;

/// <summary>The exact hydrated native, physical, logical and saved metadata preparation cut.</summary>
sealed record AuditPopulationPreparedCut(ulong Version, ulong PhysicalPosition, long Revision, string PayloadSha256, string MetadataSha256)
{
    public static AuditPopulationPreparedCut Of(AuditPopulation owner) => new(owner.Version, owner.CommittedStreamPosition,
        owner.Revision, owner.ReplayCut.Digest, owner.ReplayCut.MetadataDigest);
}
