using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.Proofs.Models;
namespace Badger.Features.SourceFacts.Models;

/// <summary>A deserialized native event together with its fully populated locator.</summary>
public sealed record ResolvedSourceFact(DomainEvent Event, SourceFactLocator Locator);
