using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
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
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>
///     Admits one positive actual staff assignment to an accepted engagement by its designated partner against the
///     exact engagement revision and acknowledges it with a fixed 202; the assignment is recorded only by the
///     ordered acceptance process.
/// </summary>
sealed class AssignServiceEngagementStaffHandler(EngagementAcceptanceAdmission admission)
    : IRequestHandler<AssignServiceEngagementStaff, OperationAcceptedResponse>
{
    public ValueTask<Result<OperationAcceptedResponse>> HandleAsync(
        IRequestContext<AssignServiceEngagementStaff> context, CancellationToken ct) =>
        admission.AssignAsync(context, ct);
}
