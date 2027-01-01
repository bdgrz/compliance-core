using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.TechnologyInventory.Services;

/// <summary>Components, information assets, and data flows share one tenant stream area.</summary>
static class TechnologyInventoryStreams
{
    public const string Area = "technology-inventory";
    public const string ManualSource = "manual";

    public static EventStreamAddress Address(Uuid tenantId, Uuid recordId) =>
        new(tenantId.ToString(), Area, recordId.ToString());

    public static EventStreamPattern TenantPattern(Uuid tenantId) =>
        EventStreamPattern.ForPattern(tenantId.ToString(), Area);
}
