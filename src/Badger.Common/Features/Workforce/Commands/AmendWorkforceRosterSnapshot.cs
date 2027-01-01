using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Events;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>
///     Freezes the current roster as an attributable amendment of an earlier roster snapshot. The
///     earlier snapshot is never changed.
/// </summary>
[Discriminator("bdgrz.snapshot.workforce_roster.amend", 1)]
public sealed record AmendWorkforceRosterSnapshot(Uuid TenantId, Uuid SnapshotId, string Reason)
    : IRequest<SnapshotRegistration>, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
