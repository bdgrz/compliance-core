using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Snapshots.Models;
namespace Badger.Features.Workforce.Queries;

/// <summary>Lists roster snapshot identities and lineage, newest first, without roster rows.</summary>
[Discriminator("bdgrz.snapshot.workforce_roster.list", 1)]
public sealed record ListWorkforceRosterSnapshots(Uuid TenantId, int? Limit = null,
    string? Cursor = null)
    : IReadOnlyRequest, IRequest<Page<PopulationSnapshotSummary>>, IWorkforceRequest, ICallable;
