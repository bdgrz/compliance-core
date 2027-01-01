using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.Snapshots.Services;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Workforce.Contracts;
using Badger.Features.Workforce.Services;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Snapshots.Models;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Projections;

/// <summary>
///     Captures the accepted roster only after both roster projections have reached their sources
///     and proves neither advanced during the read (a fenced capture), then freezes it through the reusable population snapshot primitive (R1-11d on EN-03).
/// </summary>
public sealed class WorkforceRosterSnapshotter(IPersonDirectoryReader people,
    PersonReadConsistency peopleConsistency, IWorkRelationshipDirectoryReader relationships,
    WorkRelationshipReadConsistency relationshipConsistency, PopulationSnapshotFreezer freezer)
{
    public async ValueTask<Result<SnapshotRegistration>> FreezeAsync<TRequest>(
        IRequestContext<TRequest> context, Uuid? amendsSnapshotId, string? reason,
        CancellationToken ct) where TRequest : IRequestBase
    {
        var tenantId = ((IWorkforceRequest)context.Request).TenantId;
        var peopleFence = await peopleConsistency.CaptureListFenceAsync(tenantId, ct)
            .ConfigureAwait(false);
        if (!peopleFence.IsSuccess)
            return Result<SnapshotRegistration>.Failure(peopleFence.Error);
        var relationshipsFence = await relationshipConsistency.CaptureListFenceAsync(tenantId, ct)
            .ConfigureAwait(false);
        if (!relationshipsFence.IsSuccess)
            return Result<SnapshotRegistration>.Failure(relationshipsFence.Error);

        var roster = await ReadAllAsync((cursor, token) =>
            people.ListAsync(tenantId, 200, cursor, token), ct).ConfigureAwait(false);
        var jobs = await ReadAllAsync((cursor, token) =>
            relationships.ListAsync(tenantId, 200, cursor, token), ct).ConfigureAwait(false);
        if (roster is null || jobs is null)
            return Result<SnapshotRegistration>.Failure(new RequestError(RequestErrorKind.Validation,
                $"A roster snapshot supports at most {PopulationContentIdentity.MaximumRows} rows."));
        var verifiedRoster = new List<PersonView>();
        foreach (var person in roster)
        {
            if (person.TenantId != tenantId)
                return Result<SnapshotRegistration>.Failure(new RequestError(RequestErrorKind.Conflict,
                    "The roster projection returned content outside the tenant."));
            var source = await peopleConsistency.GetAsync(tenantId, person.PersonId, person.Revision, ct).ConfigureAwait(false);
            if (!source.IsSuccess)
                return Result<SnapshotRegistration>.Failure(source.Error!);
            verifiedRoster.Add(source.Value);
        }
        // Fence: pages are read in separate transactions, so a projection that advanced after the
        // catch-up check could mix versions. Refuse rather than freeze a torn roster.
        var peopleHeld = await peopleConsistency.EnsureFenceHeldAsync(tenantId, peopleFence.Value,
            ct).ConfigureAwait(false);
        if (!peopleHeld.IsSuccess)
            return Result<SnapshotRegistration>.Failure(peopleHeld.Error);
        var relationshipsHeld = await relationshipConsistency.EnsureFenceHeldAsync(tenantId,
            relationshipsFence.Value, ct).ConfigureAwait(false);
        if (!relationshipsHeld.IsSuccess)
            return Result<SnapshotRegistration>.Failure(relationshipsHeld.Error);
        if (roster.Any(person => person.TenantId != tenantId) ||
            jobs.Any(job => job.TenantId != tenantId))
            return Result<SnapshotRegistration>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The roster projection returned content outside the tenant."));

        return await freezer.FreezeAsync(context, tenantId, WorkforceRosterSnapshotContent.Kind,
            WorkforceRosterSnapshotContent.Rows(verifiedRoster, jobs), amendsSnapshotId, reason,
            WorkforceActor.From(context), ct).ConfigureAwait(false);
    }

    static async ValueTask<List<T>?> ReadAllAsync<T>(
        Func<string?, CancellationToken, ValueTask<Page<T>>> read, CancellationToken ct)
    {
        var items = new List<T>();
        string? cursor = null;
        do
        {
            var page = await read(cursor, ct).ConfigureAwait(false);
            items.AddRange(page.Items);
            if (items.Count > PopulationContentIdentity.MaximumRows)
                return null;
            cursor = page.NextCursor;
        } while (cursor is not null);
        return items;
    }
}
