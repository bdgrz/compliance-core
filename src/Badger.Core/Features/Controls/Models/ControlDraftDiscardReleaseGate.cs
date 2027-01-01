using Microsoft.Extensions.Configuration;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.UserIdentities.Models;
namespace Badger.Features.Controls.Models;

/// <summary>
///     Prevents a new discard event from being emitted until every active reader
///     understands its discriminator.
/// </summary>
public sealed record ControlDraftDiscardReleaseGate(bool IsEnabled)
{
    public static ControlDraftDiscardReleaseGate FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new ControlDraftDiscardReleaseGate(bool.TryParse(
            configuration["Compliance:Controls:DiscardEnabled"], out var enabled) && enabled);
    }
}
