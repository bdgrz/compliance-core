using Microsoft.Extensions.Configuration;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Applications.Models;

/// <summary>Requires complete fresh declarations after compatible readers and writers are deployed.</summary>
public sealed record ApplicationGovernedDeclarationGate(bool IsEnabled)
{
    public static ApplicationGovernedDeclarationGate FromConfiguration(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return new ApplicationGovernedDeclarationGate(bool.TryParse(
            configuration["Compliance:Applications:GovernedDeclarationsEnabled"], out var enabled) && enabled);
    }
}
