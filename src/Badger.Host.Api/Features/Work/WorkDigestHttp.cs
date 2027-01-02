using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Queries;
namespace Badger.Features.Work;

/// <summary>Reads the selected tenant from its header and dispatch week from the query string.</summary>
static class WorkDigestHttp
{
    public static GetWorkDigestDispatchStatus BindStatus(HttpContext context) =>
        new(Id(context, "tenant_id"), Id(context, "member_id"), Week(context));

    static Uuid Id(HttpContext context, string name) =>
        Uuid.TryParse(name == "tenant_id"
                ? PortiaHttpBinding.ReadHeader(context, "Tenant-Id")
                : context.Request.RouteValues[name]?.ToString(),
            CultureInfo.InvariantCulture, out var value) && value != Uuid.Empty
            ? value : throw new BadHttpRequestException($"Invalid digest request identity '{name}'.");
    static DateOnly Week(HttpContext context) =>
        DateOnly.TryParseExact(PortiaHttpBinding.ReadQuery(context, "week_of"), "yyyy-MM-dd",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var week)
            ? week : throw new BadHttpRequestException("Invalid digest query week.");
}
