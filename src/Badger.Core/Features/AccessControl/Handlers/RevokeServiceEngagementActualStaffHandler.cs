using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Revokes one actual assignment of an accepted service engagement at its current revision.</summary>
sealed class RevokeServiceEngagementActualStaffHandler(ServiceEngagementCommands commands)
    : IRequestHandler<RevokeServiceEngagementActualStaff, ServiceEngagementAcceptanceView>
{
    public ValueTask<Result<ServiceEngagementAcceptanceView>> HandleAsync(
        IRequestContext<RevokeServiceEngagementActualStaff> context, CancellationToken ct) =>
        commands.RevokeAsync(context, ct);
}
