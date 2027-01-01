using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Reads the latest roster snapshot frozen at or before an instant.</summary>
[Discriminator("bdgrz.snapshot.workforce_roster.as_of", 1)]
public sealed record GetWorkforceRosterSnapshotAsOf(Uuid TenantId, DateTimeOffset AsOf)
    : IReadOnlyRequest, IRequest<WorkforceRosterSnapshotView>, IWorkforceRequest, ICallable;
