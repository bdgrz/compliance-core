using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Contracts;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.UserIdentities.Commands;
namespace Badger.Features.UserIdentities.Handlers;

/// <summary>
///     Records that one delivery attempt did not end in an accepted message, with how much that proves. An outcome of an
///     attempt that a newer attempt replaced is ignored, an exact repeat changes nothing, and a different outcome for
///     the same attempt conflicts unless it settles an ambiguous latest attempt.
/// </summary>
public sealed class RecordEmailChallengeDeliveryFailedHandler(IEmailChallengeDeliveryLedger ledger)
    : IRequestHandler<RecordEmailChallengeDeliveryFailed>
{
    public async ValueTask<Result> HandleAsync(IRequestContext<RecordEmailChallengeDeliveryFailed> context,
        CancellationToken ct)
    {
        var request = context.Request;
        if (request.CommandId == Uuid.Empty || request.ChallengeId == Uuid.Empty || request.AttemptId == Uuid.Empty ||
            request.FailedAt == default || !EmailChallengeFailureCertainty.IsDefined(request.Certainty) ||
            !EmailChallengeDeliveryOutcomes.IsFailureCode(request.FailureCode))
            return Result.Failure(new RequestError(RequestErrorKind.Validation,
                "A delivery failure requires its command, challenge, attempt, time, certainty and a redacted code."));
        var decision = await ledger.RecordOutcomeAsync(request.ChallengeId, request.AttemptId, request.Certainty,
            request.FailureCode, request.CommandId, request.FailedAt, ct).ConfigureAwait(false);
        return EmailChallengeDeliveryOutcomes.ToResult(decision);
    }
}
