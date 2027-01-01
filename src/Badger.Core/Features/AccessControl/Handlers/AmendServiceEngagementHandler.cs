using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Amends the open draft of one service engagement at its current revision.</summary>
sealed class AmendServiceEngagementHandler(ServiceEngagementCommands commands)
    : IRequestHandler<AmendServiceEngagement, ServiceEngagementView>
{
    public ValueTask<Result<ServiceEngagementView>> HandleAsync(IRequestContext<AmendServiceEngagement> context,
        CancellationToken ct) => commands.AmendAsync(context, ct);
}
