using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
namespace Badger.Features.Tenants.Services;

static class TenantDirectoryStatus
{
    public static string? After(TenantView current, DomainEvent domainEvent)
    {
        if (current.Status == "offboarding")
            return "offboarding";
        if (domainEvent is (TenantActivated or TenantActivatedV2) && current.Status == "suspended")
            return "suspended";

        return domainEvent switch
        {
            TenantSlugChanged when current.Status == "rejected" => current.RequiresActivation ? "provisioning" : "active",
            TenantSlugConfirmed when current.RequiresActivation => "provisioning",
            TenantSlugConfirmed or TenantReactivated or TenantReactivatedV2 or TenantActivated or TenantActivatedV2 => "active",
            TenantSlugRejected => "rejected",
            TenantSuspended or TenantSuspendedV2 => "suspended",
            TenantOffboardingStarted or TenantOffboardingStartedV2 => "offboarding",
            _ => null,
        };
    }
}
