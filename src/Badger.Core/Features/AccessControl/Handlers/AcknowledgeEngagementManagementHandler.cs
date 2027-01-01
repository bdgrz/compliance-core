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
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Admits the owning client's personal management decision against the exact engagement revision and service
///     epoch and acknowledges it with a fixed 202; never a professional approval.
/// </summary>
sealed class AcknowledgeEngagementManagementHandler(EngagementPersonalDecisionAdmission admission)
    : IRequestHandler<AcknowledgeEngagementManagement, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<AcknowledgeEngagementManagement> context, CancellationToken ct) =>
        admission.AcknowledgeAsync(context, ct);
}
