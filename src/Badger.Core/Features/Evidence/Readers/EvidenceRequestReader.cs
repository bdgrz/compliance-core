using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Projections;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Aggregates;
using Badger.Features.Evidence.Events;
using Badger.Features.Providers.Projections;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.Evidence.Readers;

/// <summary>
///     Reads evidence requests from their own owner streams. Every request of a program is discovered from the opening
///     facts of the tenant and hydrated from its own stream, so nothing is read from a program-wide ledger and nothing is
///     retained as command state.
/// </summary>
public sealed class EvidenceRequestReader(IAggregateReader reader, IDomainEventReader events)
{
    /// <summary>The view of one request, or null when it was not opened.</summary>
    public async ValueTask<EvidenceRequestView?> ReadViewAsync(Uuid tenantId, Uuid programId, Uuid requestId,
        CancellationToken ct = default) =>
        (await reader.HydrateAsync(new EvidenceRequest(tenantId, programId, requestId), ct).ConfigureAwait(false))
        .View();

    /// <summary>Every request of the program, in the order opened.</summary>
    public async ValueTask<EvidenceRequestSnapshot> ReadAsync(Uuid tenantId, Uuid programId,
        CancellationToken ct = default)
    {
        var opened = new List<(DateTimeOffset At, Uuid Id)>();
        await foreach (var record in events.ReadAsync(EventStreamPattern.ForPattern(tenantId.ToString(),
                           EvidenceRequest.Area), EventCursor.Start, ct).ConfigureAwait(false))
            if (!record.Event.Metadata.IsAudit && record.Event is EvidenceRequestOpened ev &&
                ev.TenantId == tenantId && ev.ProgramId == programId)
                opened.Add((ev.OpenedAt, ev.EvidenceRequestId));

        var views = new List<EvidenceRequestView>();
        foreach (var (_, id) in opened.OrderBy(static item => item.At).ThenBy(static item => item.Id.ToString(),
                     StringComparer.Ordinal))
            if (await ReadViewAsync(tenantId, programId, id, ct).ConfigureAwait(false) is { } view)
                views.Add(view);
        return new EvidenceRequestSnapshot(views);
    }
}
