using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Models;
using Badger.Features.Proofs.Models;
using Cntryl.Portia;

namespace Badger.Features.AccessControl.Processes;

[Discriminator("bdgrz.platform.primary.reconcile-signal", 1)]
sealed record ReconcilePlatformPrimarySignal(NativeFactReference Source, ImmutableContentRef Intent,
    ulong SourcePosition, ulong TargetPosition, ulong TargetRevision) : IRequest<ReceiverOutcome>;
