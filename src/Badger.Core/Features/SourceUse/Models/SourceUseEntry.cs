using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SourceUse.Services;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.SourceUse.Models;

/// <summary>
///     One slot of <see cref="SourceUseReservations" />: the grant fact and its receiver generation, and the
///     settlement fact once it exists. A slot with a settlement and no grant is a fence.
/// </summary>
public sealed record SourceUseEntry(ulong ReservationGeneration, DomainEvent? GrantFact, DomainEvent? SettleFact)
{
    /// <summary>True when granted and not settled.</summary>
    public bool IsActive => GrantFact is not null && SettleFact is null;

    /// <summary>True once settled, with or without a grant.</summary>
    public bool IsSettled => SettleFact is not null;

    /// <summary>True when the key was settled before any grant: late acquisition is refused.</summary>
    public bool IsFence => GrantFact is null && SettleFact is not null;
}
