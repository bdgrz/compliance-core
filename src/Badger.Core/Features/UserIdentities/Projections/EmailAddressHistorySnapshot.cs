using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.UserIdentities.Projections;

/// <summary>Transient complete address chronology and historical challenge fences.</summary>
public sealed record EmailAddressHistorySnapshot(IReadOnlyList<DomainEvent> Facts,
    IReadOnlyDictionary<Uuid, EmailAddress.RecoveryClaim> Claims, IReadOnlySet<Uuid> CompletedRecoveries);
