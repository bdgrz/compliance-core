using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.Operations.Models;

/// <summary>Read-only scoped locator; the same close id on different periods is retained as an explicit ambiguity.</summary>
public sealed record ObservationPeriodCloseIdentity(Uuid TenantId, Uuid ProgramId, Uuid CloseId, Uuid PeriodId,
    int Version, long PeriodRevision, string SnapshotSha256, NativeFactReference Source);
