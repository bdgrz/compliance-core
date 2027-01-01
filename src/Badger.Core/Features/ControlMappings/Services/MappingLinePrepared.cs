using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.ControlMappings.Services;

/// <summary>The exact hydrated append cut and prepared immutable native fact.</summary>
public sealed class MappingLinePrepared
{
    internal MappingLinePrepared(long beforeRevision, ulong ownerVersion, ulong physicalPosition, string replayDigest, DomainEvent fact) =>
        (BeforeRevision, OwnerVersion, PhysicalPosition, ReplayDigest, Fact) = (beforeRevision, ownerVersion, physicalPosition, replayDigest, fact);
    public long BeforeRevision { get; }
    public ulong OwnerVersion { get; }
    public ulong PhysicalPosition { get; }
    internal string ReplayDigest { get; }
    internal DomainEvent Fact { get; }
}
