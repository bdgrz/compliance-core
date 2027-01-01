using System.Globalization;
using System.Text;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Rules;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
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
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Remediation.Rules;
using Badger.Features.Retention.Models;
using Badger.Features.Risks.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Exports.Commands;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Models;

sealed record WorkDigestSourceItem(Uuid ProgramId, string ProgramName,
    WorkQueueItemView Item);

static class WorkDigestContentComposer
{
    public static WorkDigestDeliveryMessage? Compose(Uuid tenantId, Uuid memberId,
        DateOnly weekOf, string tenantSlug, Uuid messageId, string recipient,
        IEnumerable<WorkDigestSourceItem> sourceItems, WorkDigestDeliverySettings settings)
    {
        var selected = sourceItems
            .Where(candidate => candidate.Item.AssigneeMemberId == memberId &&
                candidate.Item.DueOn is { } dueOn &&
                (dueOn < weekOf || dueOn <= weekOf.AddDays(7)))
            .DistinctBy(static candidate => (candidate.ProgramId, candidate.Item.WorkItemId))
            .OrderBy(static candidate => candidate.Item.DueOn)
            .ThenBy(static candidate => candidate.ProgramId.ToString(), StringComparer.Ordinal)
            .ThenBy(static candidate => candidate.Item.WorkItemId.ToString(), StringComparer.Ordinal)
            .Take(200)
            .ToArray();
        if (selected.Length == 0)
            return null;

        var lines = new StringBuilder();
        lines.Append("Weekly work digest for the week of ")
            .Append(weekOf.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))
            .AppendLine().AppendLine();
        AppendSection(lines, "Overdue", selected.Where(candidate => candidate.Item.DueOn < weekOf),
            tenantId, tenantSlug, settings);
        AppendSection(lines, "Due soon", selected.Where(candidate => candidate.Item.DueOn >= weekOf),
            tenantId, tenantSlug, settings);
        lines.AppendLine("Open each item in the application to review its current status and access.");
        return new WorkDigestDeliveryMessage(messageId, recipient, "Your weekly work digest",
            lines.ToString(), selected.Select(candidate => candidate.Item.WorkItemId).ToArray());
    }

    static void AppendSection(StringBuilder lines, string title,
        IEnumerable<WorkDigestSourceItem> candidates, Uuid tenantId, string tenantSlug,
        WorkDigestDeliverySettings settings)
    {
        var items = candidates.ToArray();
        if (items.Length == 0)
            return;
        lines.AppendLine(title + ":");
        foreach (var candidate in items)
        {
            var dueOn = candidate.Item.DueOn!.Value;
            var link = settings.CreateWorkItemUri(tenantId, tenantSlug, candidate.ProgramId,
                candidate.Item.WorkItemId);
            if (link is null)
                throw new InvalidOperationException("The weekly digest client link is invalid.");
            lines.Append("- ").Append(OneLine(candidate.ProgramName)).Append(": ")
                .Append(OneLine(candidate.Item.Summary)).Append(" (due ")
                .Append(dueOn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).AppendLine(")")
                .Append("  ").AppendLine(link.AbsoluteUri);
        }
        lines.AppendLine();
    }

    static string OneLine(string value) => string.Join(' ', value.Split(['\r', '\n'],
        StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
}
