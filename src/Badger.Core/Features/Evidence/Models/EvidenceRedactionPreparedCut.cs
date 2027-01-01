using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Evidence.Aggregates;
namespace Badger.Features.Evidence.Models;

/// <summary>Exact native, physical, business and payload/metadata prefix prepared before append.</summary>
sealed record EvidenceRedactionPreparedCut(ulong Version, ulong PhysicalPosition, long Revision, string Digest, string MetadataDigest)
{
    public static EvidenceRedactionPreparedCut Of(EvidenceRedaction owner) =>
        new(owner.Version, owner.CommittedStreamPosition, owner.Revision, owner.ReplayCut.Digest, owner.ReplayCut.MetadataDigest);
}
