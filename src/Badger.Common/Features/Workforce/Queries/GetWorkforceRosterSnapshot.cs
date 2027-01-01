using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Reads a frozen roster; the manager chain is returned only with its field permission.</summary>
[Discriminator("bdgrz.snapshot.workforce_roster.get", 1)]
public sealed record GetWorkforceRosterSnapshot(Uuid TenantId, Uuid SnapshotId)
    : IReadOnlyRequest, IRequest<WorkforceRosterSnapshotView>, IWorkforceRequest, ICallable;
