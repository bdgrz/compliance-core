using Cntryl.Portia;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.TechnologyInventory.Services;

static class VisibleTechnologyInventoryPage
{
    public static async ValueTask<Page<T>> ReadAsync<T>(int limit, string? cursor,
        Func<int, string?, ValueTask<Page<T>>> read,
        Func<T, ValueTask<bool>> isVisible, Func<T, bool> belongsToRequest)
    {
        var visible = new List<T>(limit);
        var scanCursor = cursor;
        while (true)
        {
            var page = await read(limit - visible.Count, scanCursor).ConfigureAwait(false);
            foreach (var item in page.Items)
            {
                if (!belongsToRequest(item))
                    throw new ForeignDirectoryItemException();
                if (await isVisible(item).ConfigureAwait(false))
                    visible.Add(item);
            }

            if (visible.Count == limit || page.NextCursor is null)
                return new Page<T>([.. visible], page.NextCursor);
            scanCursor = page.NextCursor;
        }
    }

    public sealed class ForeignDirectoryItemException : Exception
    {
    }
}
