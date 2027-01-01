using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceUse.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.Providers.Projections;
using Badger.Features.Retention.Commands;
using Badger.Features.SourceUse.Handlers;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     The practice subject pair of the generic settle receiver. The terminal fact is resolved from the engagement
///     owner; a completed operation requires its exact permanent commitment, a rejected one fences the key so a
///     delayed reservation is refused. A settlement never removes a permanent commitment.
/// </summary>
sealed class SettlePracticeIndependenceReservationHandler(IAggregateReader reader, IAggregateExecutor executor,
    IImmutableContentStore content, TimeProvider clock, EngagementAcceptanceVerifier verifier)
    : SettleSourceUseHandler<PracticeIndependenceCommitment, SettlePracticeIndependenceReservation>(reader, executor,
        content, clock)
{
    protected override PracticeIndependenceCommitment Open(SettlePracticeIndependenceReservation request,
        Uuid selectedCommandId) =>
        new(EngagementPersonalDecisionVerifier.TenantOf(request.Target), request.SubjectKind, request.SubjectId,
            selectedCommandId);

    protected override ValueTask<Result<SourceUseSource>> VerifyAsync(SettlePracticeIndependenceReservation request,
        CancellationToken ct) => verifier.SettleAsync(request.Source, request.Intent, request.OperationId, Uuid.Empty,
        request.CommandId, request.Target, request.Generation, nameof(SettlePracticeIndependenceReservation), ct);

    protected override Func<PracticeIndependenceCommitment, OperationProvenance, ImmutableContentRef, long, Result> SettleOperation() =>
        (PracticeIndependenceCommitment owner, OperationProvenance provenance, ImmutableContentRef intent,
            long generation) => owner.SettleReservation(provenance, intent, generation);
}
