using Cntryl.Portia;
using Microsoft.Extensions.Configuration;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Controls.Models;

/// <summary>
///     Prevents successor, retirement-proposal, and retirement events from being emitted until
///     every active reader understands their discriminators.
/// </summary>
public sealed record ControlLifecycleReleaseGate(bool IsEnabled)
{
    public static ControlLifecycleReleaseGate FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new ControlLifecycleReleaseGate(bool.TryParse(
            configuration["Compliance:Controls:LifecycleEnabled"], out var enabled) && enabled);
    }

    internal static RequestError Unavailable => new(RequestErrorKind.Conflict,
        "Control successors and retirement are unavailable until all active event readers are upgraded.");
}
