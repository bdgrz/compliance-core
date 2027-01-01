using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Commands;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Creates the draft of one service engagement on its own owner at revision zero.</summary>
sealed class CreateServiceEngagementHandler(ServiceEngagementCommands commands)
    : IRequestHandler<CreateServiceEngagement, ServiceEngagementView>
{
    public ValueTask<Result<ServiceEngagementView>> HandleAsync(IRequestContext<CreateServiceEngagement> context,
        CancellationToken ct) => commands.CreateAsync(context, ct);
}
