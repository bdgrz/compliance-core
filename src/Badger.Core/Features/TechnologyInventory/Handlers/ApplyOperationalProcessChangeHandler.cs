using Cntryl.Portia;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.TechnologyInventory.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Processes.Models;
using Badger.Features.TechnologyInventory.Aggregates;
using Badger.Features.TechnologyInventory.Commands;
using Badger.Features.TechnologyInventory.Models;
namespace Badger.Features.TechnologyInventory.Handlers;

/// <summary>Applies the accepted operational process change once its needed claims are held; a canceled change is a terminal no-op.</summary>
public sealed class ApplyOperationalProcessChangeHandler(NamedRecordReceivers receivers)
    : IRequestHandler<ApplyOperationalProcessChange, ReceiverOutcome>
{
    /// <inheritdoc />
    public async ValueTask<Result<ReceiverOutcome>> HandleAsync(IRequestContext<ApplyOperationalProcessChange> context,
        CancellationToken ct)
    {
        var request = context.Request;
        var verified = request.Source switch
        {
            ApplyOperationalProcessChangeSourceProof.ClaimedProof claimed =>
                await receivers.VerifyAsync(claimed.Fact, ct).ConfigureAwait(false),
            ApplyOperationalProcessChangeSourceProof.AcceptedProof accepted =>
                await receivers.VerifyAsync(accepted.Fact, ct).ConfigureAwait(false),
            _ => throw new InvalidOperationException("Unknown apply source proof."),
        };
        if (!verified.IsSuccess)
            return Result<ReceiverOutcome>.Failure(verified.Error!);
        return await receivers.ApplyAsync(OperationalProcessNames.Descriptor, new NameChangeStep(request.CommandId,
            request.Target, request.OperationId, request.Generation, request.ExpectedRevision, request.Intent,
            request.RecordId), verified.Value!,
            (OperationalProcess record, ApplyAttempt attempt) => record.ApplyChange(attempt.Operation, attempt.Intent,
                attempt.Content, attempt.Actor, attempt.ChangedAt, attempt.Result), context, ct)
            .ConfigureAwait(false);
    }
}
