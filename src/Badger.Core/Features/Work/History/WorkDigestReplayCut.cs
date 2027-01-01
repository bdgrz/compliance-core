using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Work.History;

/// <summary>Bounded complete replay commitment and exact finalized native/physical append cut.</summary>
sealed class WorkDigestReplayCut
{
    bool _verified;
    ulong _version;
    ulong _position;
    public string Digest { get; private set; } = WorkDigestReplayDigest.Empty;
    public void Observe(DomainEvent fact)
    {
        Digest = WorkDigestReplayDigest.Append(Digest, fact);
        _verified = false;
    }
    public void Confirm(Aggregate owner, string digest)
    {
        if (Digest != digest)
            throw new ImmutableContentIntegrityException("The digest raw source differs from its actual hydrated payload/metadata prefix.");
        (_verified, _version, _position) = (true, owner.Version, owner.CommittedStreamPosition);
    }
    public bool Allows(Aggregate owner) => owner.Version == 0 && owner.CommittedStreamPosition == 0 &&
        Digest == WorkDigestReplayDigest.Empty || _verified && _version == owner.Version && _position == owner.CommittedStreamPosition;
}
