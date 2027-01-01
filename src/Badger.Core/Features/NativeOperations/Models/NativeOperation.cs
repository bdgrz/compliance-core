using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Services;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
namespace Badger.Features.NativeOperations.Models;

/// <summary>
/// One root native admission on a first owner. <paramref name="Hydrate"/> builds a fresh owner instance selected
/// for the binding's logical id; <paramref name="Prepare"/> checks guards against hydrated state and shapes the
/// first response without raising; <paramref name="Apply"/> re-checks and raises the native fact carrying the
/// frozen first response.
/// </summary>
public sealed record NativeOperation<TAggregate>(AcceptedOperationBinding Binding, Func<TAggregate> Hydrate,
    Func<TAggregate, NativeAcceptance> Acceptance,
    Func<TAggregate, CancellationToken, ValueTask<Result<FirstResponseDescriptor>>> Prepare,
    Func<TAggregate, ImmutableContentRef, Result> Apply) where TAggregate : Aggregate
{
    /// <summary>Adapts synchronous preparation while preserving acceptance-before-preparation ordering.</summary>
    public NativeOperation(AcceptedOperationBinding binding, Func<TAggregate> hydrate,
        Func<TAggregate, NativeAcceptance> acceptance, Func<TAggregate, Result<FirstResponseDescriptor>> prepare,
        Func<TAggregate, ImmutableContentRef, Result> apply)
        : this(binding, hydrate, acceptance, (aggregate, _) => ValueTask.FromResult(prepare(aggregate)), apply)
    {
    }
}
