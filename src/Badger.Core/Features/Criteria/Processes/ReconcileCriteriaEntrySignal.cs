using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Processes;

[Discriminator("bdgrz.criteria.reconcile-entry-signal", 1)]
sealed record ReconcileCriteriaEntrySignal(NativeFactReference Source, ulong Position,
    ImmutableContentRef Intent) : IRequest<ReceiverOutcome>;
