using System.Globalization;
using System.Text.Json;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.SourceFacts.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Aggregates;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work;

/// <summary>Reads the selected tenant from its header and the program scope from its query parameter.</summary>
static class WorkAssignmentHttp
{
    public sealed record ClaimBody(long ExpectedRevision);
    public sealed record AssignBody(long ExpectedRevision, Uuid AssigneeMemberId, string? Reason = null);
    public sealed record DelegateBody(long ExpectedRevision, Uuid AssigneeMemberId, string Reason);
    public sealed record EscalateBody(long ExpectedRevision, string Reason);

    public static async ValueTask<ClaimWorkItem> BindClaimAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var (command, tenant, program, item) = Scope(context, document.RootElement);
        return new ClaimWorkItem(command, tenant, program, item, Revision<ClaimWorkItem>(context, document.RootElement));
    }
    public static async ValueTask<AssignWorkItem> BindAssignAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var (command, tenant, program, item) = Scope(context, document.RootElement);
        var options = PortiaHttpBinding.GetJsonOptions(context);
        return new AssignWorkItem(command, tenant, program, item, Revision<AssignWorkItem>(context, document.RootElement),
            PortiaHttpBinding.ReadBody<AssignWorkItem, Uuid>(document.RootElement, options, 5, "AssigneeMemberId", "assignee_member_id", false, false, default),
            PortiaHttpBinding.ReadBody<AssignWorkItem, string?>(document.RootElement, options, 6, "Reason", "reason", true, true, default));
    }
    public static async ValueTask<DelegateWorkItem> BindDelegateAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var (command, tenant, program, item) = Scope(context, document.RootElement);
        var options = PortiaHttpBinding.GetJsonOptions(context);
        return new DelegateWorkItem(command, tenant, program, item, Revision<DelegateWorkItem>(context, document.RootElement),
            PortiaHttpBinding.ReadBody<DelegateWorkItem, Uuid>(document.RootElement, options, 5, "AssigneeMemberId", "assignee_member_id", false, false, default),
            PortiaHttpBinding.ReadBody<DelegateWorkItem, string>(document.RootElement, options, 6, "Reason", "reason", false, false, default!));
    }
    public static async ValueTask<EscalateWorkItem> BindEscalateAsync(HttpContext context, CancellationToken ct)
    {
        using var document = await PortiaHttpBinding.ReadJsonBodyAsync(context, true, ct).ConfigureAwait(false);
        var (command, tenant, program, item) = Scope(context, document.RootElement);
        return new EscalateWorkItem(command, tenant, program, item, Revision<EscalateWorkItem>(context, document.RootElement),
            PortiaHttpBinding.ReadBody<EscalateWorkItem, string>(document.RootElement, PortiaHttpBinding.GetJsonOptions(context), 5, "Reason", "reason", false, false, default!));
    }
    static long Revision<T>(HttpContext context, JsonElement body) where T : IRequestBase => PortiaHttpBinding.ReadBody<T, long>(body,
        PortiaHttpBinding.GetJsonOptions(context), 4, "ExpectedRevision", "expected_revision", false, false, default);

    static (Uuid Command, Uuid Tenant, Uuid Program, Uuid Item) Scope(HttpContext context, JsonElement body)
    {
        var values = new List<Uuid>(4);
        foreach (var name in new[] { "command_id", "tenant_id", "program_id", "work_item_id" })
        {
            var raw = name switch
            {
                "tenant_id" => PortiaHttpBinding.ReadHeader(context, "Tenant-Id"),
                "program_id" => PortiaHttpBinding.ReadQuery(context, "program_id"),
                _ => context.Request.RouteValues[name]?.ToString(),
            };
            if (!Uuid.TryParse(raw, CultureInfo.InvariantCulture, out var value) || value == Uuid.Empty)
                throw new BadHttpRequestException($"Invalid work assignment identity '{name}'.");
            if (body.TryGetProperty(name, out var supplied) && (supplied.ValueKind != JsonValueKind.String ||
                !Uuid.TryParse(supplied.GetString(), CultureInfo.InvariantCulture, out var parsed) || parsed != value))
                throw new BadHttpRequestException("A body identity conflicts with the selected work assignment scope.");
            values.Add(value);
        }
        return (values[0], values[1], values[2], values[3]);
    }
}
