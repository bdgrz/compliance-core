using System.Text.Json;
using Badger.Features.AccessControl.Events;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Projections;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Exports.Commands;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Cntryl.Fitz;
using Cntryl.Portia;
namespace Badger.Features.AccessControl.Readers;

sealed class FitzAccessGrantDirectory(IKvClient client, IDomainEventReader events)
    : FitzKvProjectionStore(client, AccessGrantProjectionKeys.Route, AccessGrantProjectionKeys.Projector),
      IAccessGrantDirectory, IAccessGrantProjection
{
    public async ValueTask<AccessGrantSetView> ListAsync(Uuid tenantId, CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        var stored = await tx.GetAsync(AccessGrantProjectionKeys.State, ct).ConfigureAwait(false);
        if (stored is not KvFound { Value: var storedBytes })
            return new AccessGrantSetView(tenantId, 0, []);
        var state = JsonSerializer.Deserialize(storedBytes.Span,
            ComplianceCoreJsonContext.Default.AccessGrantProjectionState);
        return state?.ToView(tenantId) ??
               throw new InvalidOperationException("The access grant projection state could not be read.");
    }

    public async ValueTask<AccessGrantView?> GetAsync(Uuid tenantId, Uuid grantId,
        CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        var stored = await tx.GetAsync(AccessGrantProjectionKeys.State, ct).ConfigureAwait(false);
        if (stored is not KvFound { Value: var storedBytes })
            return null;
        var state = JsonSerializer.Deserialize(storedBytes.Span,
            ComplianceCoreJsonContext.Default.AccessGrantProjectionState);
        if (state is null)
            throw new InvalidOperationException("The access grant projection state could not be read.");
        return state.ToView(tenantId).Grants.SingleOrDefault(item => item.GrantId == grantId);
    }

    public async ValueTask<Uuid?> GetMembershipEpisodeIdAsync(Uuid tenantId, Uuid grantId,
        CancellationToken ct = default)
    {
        await using var tx = await BeginReadAsync(tenantId.ToString(), ct).ConfigureAwait(false);
        var stored = await tx.GetAsync(AccessGrantProjectionKeys.State, ct).ConfigureAwait(false);
        if (stored is not KvFound { Value: var storedBytes })
            return null;
        var state = JsonSerializer.Deserialize(storedBytes.Span,
            ComplianceCoreJsonContext.Default.AccessGrantProjectionState);
        if (state is null)
            throw new InvalidOperationException("The access grant projection state could not be read.");
        return state.GetMembershipEpisodeId(grantId);
    }

    public async ValueTask<IReadOnlySet<Uuid>> FindPendingRevocationsAsync(Uuid tenantId,
        IReadOnlySet<Uuid> grantIds, CancellationToken ct = default)
    {
        if (grantIds.Count == 0)
            return new HashSet<Uuid>();

        var pattern = EventStreamPattern.ForPattern(tenantId.ToString());
        var checkpoint = await base.LoadCheckpointAsync(new CheckpointIdentity(
                AccessGrantProjectionKeys.Projector, pattern), ct)
            .ConfigureAwait(false);
        var pending = new HashSet<Uuid>();
        await foreach (var record in events.ReadAsync(pattern, checkpoint.Cursor, ct)
                           .ConfigureAwait(false))
        {
            if (record.Event is AccessGrantRevoked revoked && revoked.TenantId == tenantId &&
                grantIds.Contains(revoked.GrantId))
                pending.Add(revoked.GrantId);
        }
        return pending;
    }

    public async ValueTask ApplyAsync(DomainEvent domainEvent, CancellationToken ct = default)
    {
        if (domainEvent is not AccessGrantIssued and not AccessGrantRevoked)
            return;

        var stored = await Transaction.GetAsync(AccessGrantProjectionKeys.State, ct).ConfigureAwait(false);
        var state = stored is KvFound { Value: var storedBytes }
            ? JsonSerializer.Deserialize(storedBytes.Span,
                ComplianceCoreJsonContext.Default.AccessGrantProjectionState)
            : new AccessGrantProjectionState();
        if (state is null)
            throw new InvalidOperationException("The access grant projection state could not be read.");

        var priorRevision = state.Revision;
        state.Apply(domainEvent);
        if (state.Revision == priorRevision)
            return;

        var json = JsonSerializer.SerializeToUtf8Bytes(state,
            ComplianceCoreJsonContext.Default.AccessGrantProjectionState);
        await Transaction.PutAsync(AccessGrantProjectionKeys.State, json, ct).ConfigureAwait(false);
    }

}
