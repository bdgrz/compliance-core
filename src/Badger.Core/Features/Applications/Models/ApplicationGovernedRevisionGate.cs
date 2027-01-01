using Microsoft.Extensions.Configuration;
using Badger.Features.AccessControl.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Risks.Models;
namespace Badger.Features.Applications.Models;

/// <summary>Requires complete resulting content for application revisions when explicitly enabled.</summary>
public sealed record ApplicationGovernedRevisionGate(bool IsEnabled)
{
    public static ApplicationGovernedRevisionGate FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new ApplicationGovernedRevisionGate(bool.TryParse(
            configuration["Compliance:Applications:GovernedRevisionsEnabled"], out var enabled) && enabled);
    }
}
