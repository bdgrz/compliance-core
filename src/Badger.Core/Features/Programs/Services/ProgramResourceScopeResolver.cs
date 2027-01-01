using Cntryl.Fitz.Extensions;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Models;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Contracts;
using Badger.Features.Programs.Models;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Boundaries.Aggregates;
using Badger.Features.Boundaries.Readers;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Programs.Aggregates;
using Badger.Features.Programs.Commands;
using Badger.Features.Providers.Projections;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.Snapshots.Readers;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Applications.Services;
namespace Badger.Features.Programs.Services;

sealed class ProgramResourceScopeResolver(IProgramDirectoryReader programs,
    IBoundaryDirectoryReader boundaries,
    IClientServiceDirectoryReader services, ISnapshotDirectoryReader snapshots,
    IAggregateReader reader)
    : IProgramResourceScopeResolver
{
    public async ValueTask<bool> IsTenantProgramAsync(Uuid tenantId, Uuid programId,
        CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || programId == Uuid.Empty)
            return false;
        var program = await programs.GetAsync(tenantId, programId, ct).ConfigureAwait(false);
        if (program is not null)
            return program.TenantId == tenantId && program.ProgramId == programId;

        // A successful CreateProgram command commits its source event before the directory
        // catches up. The aggregate stream is addressed by both tenant and program ID.
        var source = await reader.HydrateAsync(new ComplianceProgram(tenantId, programId), ct)
            .ConfigureAwait(false);
        return source.IsCreated;
    }

    public async ValueTask<bool> IsTenantApplicationAsync(Uuid tenantId, Uuid applicationId,
        CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || applicationId == Uuid.Empty)
            return false;
        // A preview spans Programs, but the application ID itself must exist in this tenant
        // before an organization-wide grant is evaluated.
        var source = await reader.HydrateApplicationAsync(tenantId, applicationId, ct).ConfigureAwait(false);
        return source.IsCreated;
    }

    public async ValueTask<Uuid?> ResolveProgramIdAsync(Uuid tenantId,
        IProgramResourceRequest request, CancellationToken ct = default)
    {
        if (tenantId == Uuid.Empty || request.TenantId != tenantId || request.ResourceId == Uuid.Empty ||
            !Enum.IsDefined(request.ResourceKind))
            return null;

        var programId = request.ResourceKind switch
        {
            ProgramResourceKind.Boundary => await ResolveBoundaryAsync(tenantId, request.ResourceId, ct)
                .ConfigureAwait(false),
            ProgramResourceKind.ClientService => await ResolveClientServiceAsync(tenantId,
                    request.ResourceId, ct)
                .ConfigureAwait(false),
            ProgramResourceKind.Snapshot => await ResolveSnapshotAsync(tenantId, request.ResourceId, ct)
                .ConfigureAwait(false),
            _ => null,
        };
        return programId is { } id && await IsTenantProgramAsync(tenantId, id, ct)
                .ConfigureAwait(false)
            ? id
            : null;
    }

    async ValueTask<Uuid?> ResolveBoundaryAsync(Uuid tenantId, Uuid boundaryId,
        CancellationToken ct)
    {
        // Current native owner metadata remains available while its body projection catches up.
        // Scope authorization must not require the latest body before an accepted retry can run.
        var source = await reader.HydrateAsync(new SystemBoundary(tenantId, boundaryId), ct)
            .ConfigureAwait(false);
        if (source.IsCreated)
            return source.ProgramId;
        var boundary = await boundaries.GetAsync(tenantId, boundaryId, ct).ConfigureAwait(false);
        if (boundary is not null)
            return boundary.TenantId == tenantId && boundary.BoundaryId == boundaryId
                ? boundary.ProgramId
                : null;
        return null;
    }

    async ValueTask<Uuid?> ResolveClientServiceAsync(Uuid tenantId, Uuid serviceId,
        CancellationToken ct)
    {
        var service = await services.GetAsync(tenantId, serviceId, ct).ConfigureAwait(false);
        if (service is not null)
            return service.TenantId == tenantId && service.ServiceId == serviceId
                ? service.ProgramId
                : null;
        var source = await reader.HydrateAsync(new ClientService(tenantId, serviceId), ct)
            .ConfigureAwait(false);
        return source.IsCreated ? source.ProgramId : null;
    }

    async ValueTask<Uuid?> ResolveSnapshotAsync(Uuid tenantId, Uuid snapshotId,
        CancellationToken ct)
    {
        var snapshot = await snapshots.GetAsync(tenantId, snapshotId, ct).ConfigureAwait(false);
        if (snapshot is not null)
            return snapshot.TenantId == tenantId && snapshot.SnapshotId == snapshotId
                ? snapshot.ProgramId
                : null;
        var source = await reader.HydrateAsync(new ImmutableSnapshot(tenantId, snapshotId), ct)
            .ConfigureAwait(false);
        return source.IsFrozen && source.EventTenantId == tenantId &&
            source.EventSnapshotId == snapshotId ? source.ProgramId : null;
    }
}
