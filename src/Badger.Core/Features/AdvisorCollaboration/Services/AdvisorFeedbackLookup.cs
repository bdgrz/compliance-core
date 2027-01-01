using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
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
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AdvisorCollaboration.Aggregates;
using Badger.Features.AdvisorCollaboration.Readers;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AdvisorCollaboration.Services;

/// <summary>
///     Tells a feedback thread that does not exist from one that the handoff admitted and that is not materialized
///     yet. The admission is the authority: an admitted thread is only waiting for its independent materialization.
/// </summary>
static class AdvisorFeedbackLookup
{
    /// <summary>Success when the thread exists; a retryable conflict when it is admitted; otherwise not found.</summary>
    public static async ValueTask<Result> RequireMaterializedAsync(AdvisorFeedbackReader threads, AdvisorFeedbackThread thread,
        Uuid tenantId, Uuid programId, Uuid handoffId, Uuid feedbackId, CancellationToken ct)
    {
        if (thread.IsMaterialized)
            return Result.Success;
        var admitted = await threads.HasAdmissionAsync(tenantId, programId, handoffId, feedbackId, ct).ConfigureAwait(false);
        return admitted
            ? Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The advisor feedback is not materialized yet; retry shortly.", true))
            : Result.Failure(new RequestError(RequestErrorKind.NotFound, "The advisor feedback was not found."));
    }
}
