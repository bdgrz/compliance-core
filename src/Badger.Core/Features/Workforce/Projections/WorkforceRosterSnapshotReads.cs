using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Rules;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Rules;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessControl.Authorizers;
using Badger.Features.Workforce.Authorizers;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Projections;

/// <summary>Reads a roster snapshot from its immutable source and redacts restricted fields.</summary>
static class WorkforceRosterSnapshotReads
{
    public static async ValueTask<Result<WorkforceRosterSnapshotView>> ReadAsync<TRequest>(
        IRequestContext<TRequest> context, IAggregateReader reader,
        IPermissionAuthorizer permissions, Uuid tenantId, Uuid snapshotId, CancellationToken ct)
        where TRequest : IRequestBase
    {
        var content = await PopulationSnapshotContent.ReadAsync(reader, tenantId, snapshotId,
            WorkforceRosterSnapshotContent.Kind, ct).ConfigureAwait(false);
        if (!content.IsSuccess)
            return Result<WorkforceRosterSnapshotView>.Failure(new RequestError(content.Error.Kind,
                content.Error.Kind == RequestErrorKind.NotFound
                    ? "The roster snapshot was not found."
                    : "The stored roster snapshot failed integrity verification."));
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : throw new InvalidOperationException("WorkforceAuthorizer must reject this actor.");
        var managerChain = await FieldRestrictions.ForActorAsync(permissions, tenantId, userId,
            FieldClasses.WorkforceManagerChain, ct).ConfigureAwait(false);
        return Result<WorkforceRosterSnapshotView>.Success(
            WorkforceRosterSnapshotContent.ToView(tenantId, content.Value.Snapshot,
                content.Value.Rows, managerChain));
    }
}
