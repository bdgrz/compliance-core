using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.AccessControl.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Closes one open service engagement at its current revision.</summary>
sealed class CloseServiceEngagementHandler(ServiceEngagementCommands commands)
    : IRequestHandler<CloseServiceEngagement, ServiceEngagementView>
{
    public ValueTask<Result<ServiceEngagementView>> HandleAsync(IRequestContext<CloseServiceEngagement> context,
        CancellationToken ct) => commands.CloseAsync(context, ct);
}
