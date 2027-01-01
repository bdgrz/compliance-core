using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Responsibilities.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Admits the designated partner's personal independence evaluation against the exact engagement revision, service
///     epoch and ratified rule version and acknowledges it with a fixed 202; admission alone approves nothing.
/// </summary>
sealed class RecordPartnerIndependenceEvaluationHandler(EngagementPersonalDecisionAdmission admission)
    : IRequestHandler<RecordPartnerIndependenceEvaluation, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<RecordPartnerIndependenceEvaluation> context, CancellationToken ct) =>
        admission.EvaluateAsync(context, ct);
}
