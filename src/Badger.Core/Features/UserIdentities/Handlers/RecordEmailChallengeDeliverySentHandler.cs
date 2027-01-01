using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Records that the relay accepted one delivery attempt. An outcome of an attempt that a newer attempt replaced is
///     ignored, an exact repeat changes nothing, and a different outcome for the same attempt conflicts.
/// </summary>
public sealed class RecordEmailChallengeDeliverySentHandler(IEmailChallengeDeliveryLedger ledger)
    : IRequestHandler<RecordEmailChallengeDeliverySent>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<RecordEmailChallengeDeliverySent> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ChallengeId == Uuid.Empty || request.AttemptId == Uuid.Empty ||
            request.SentAt == default)
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A delivery outcome requires its command, challenge, attempt and time."));
        var decision = await ledger.RecordOutcomeAsync(request.ChallengeId, request.AttemptId,
            EmailChallengeDeliveryAttempt.Sent, null, request.CommandId, request.SentAt, ct).ConfigureAwait(false);
        return EmailChallengeDeliveryOutcomes.ToResult(decision);
    }
}
