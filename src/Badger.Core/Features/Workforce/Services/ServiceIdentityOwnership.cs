using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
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
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
using Badger.Features.Workforce.Readers;
namespace Badger.Features.Workforce.Services;

/// <summary>Evaluates whether non-human identities are unowned work as of today.</summary>
public sealed class ServiceIdentityOwnership(IWorkforceObservationDirectoryReader roster,
    IAggregateReader reader, WorkforceObservationReadConsistency consistency, TimeProvider clock)
{
    public async ValueTask<Result<IReadOnlyList<ServiceIdentityView>>> EvaluateAsync(Uuid tenantId,
        IReadOnlyList<ServiceIdentityView> identities, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(identities);
        var ready = await consistency.EnsureCaughtUpAsync(tenantId, ct).ConfigureAwait(false);
        if (!ready.IsSuccess)
            return Result<IReadOnlyList<ServiceIdentityView>>.Failure(ready.Error);
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var evaluated = new List<ServiceIdentityView>(identities.Count);
        foreach (var identity in identities)
        {
            IReadOnlyList<string> statuses = [];
            var teamActive = false;
            if (identity.LifecycleStatus != "retired")
            {
                if (identity.OwnerKind == "person")
                    statuses = await roster.ListRelationshipStatusesAsync(tenantId,
                        identity.OwnerId, ct).ConfigureAwait(false);
                else
                    teamActive = (await reader.HydrateAsync(new Team(tenantId, identity.OwnerId),
                        ct).ConfigureAwait(false)).IsActive;
            }
            var reasons = ServiceIdentityAccountability.Evaluate(identity.LifecycleStatus,
                identity.ReviewBy, today, identity.OwnerKind, statuses, teamActive);
            evaluated.Add(identity with
            {
                Unowned = reasons.Count > 0,
                UnownedReasons = reasons,
                Expired = ServiceIdentityAccountability.IsExpired(identity.LifecycleStatus,
                    identity.ExpiresOn, today),
            });
        }
        return Result<IReadOnlyList<ServiceIdentityView>>.Success(evaluated);
    }
}
