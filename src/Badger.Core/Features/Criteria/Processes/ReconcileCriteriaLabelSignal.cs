using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Processes;

/// <summary>Reconciles one durable source signal; only a process worker may dispatch it.</summary>
[Discriminator("bdgrz.criteria.reconcile-label-signal", 1)]
sealed record ReconcileCriteriaLabelSignal(NativeFactReference Source, ulong Position,
    ImmutableContentRef Intent) : IRequest<ReceiverOutcome>;
