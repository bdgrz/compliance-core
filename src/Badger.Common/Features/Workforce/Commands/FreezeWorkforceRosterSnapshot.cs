using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.Snapshots.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.Workforce.Commands;

/// <summary>Freezes the tenant's accepted people and work relationships as an immutable roster snapshot.</summary>
[Discriminator("bdgrz.snapshot.workforce_roster.freeze", 1)]
public sealed record FreezeWorkforceRosterSnapshot(Uuid TenantId)
    : IRequest<SnapshotRegistration>, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
