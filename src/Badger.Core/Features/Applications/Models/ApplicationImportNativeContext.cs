using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Applications.Models;

/// <summary>The actual native source cut, before immutable plan preparation.</summary>
sealed record ApplicationImportNativeContext(Uuid TenantId, ApplicationImportBatch Batch)
{
    public ImmutableContentRef PlanRef => Batch.Plan!.FrozenPlan;
}
