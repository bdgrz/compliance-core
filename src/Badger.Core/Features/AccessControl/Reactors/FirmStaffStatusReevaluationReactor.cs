using Cntryl.Portia;
using Badger.Features.AccessControl.History;
using Badger.Features.AccessControl.Models;
using Badger.Features.AdvisorCollaboration.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NativeOperations.History;
using Badger.Features.Operations.History;
using Badger.Features.Processes.Processes;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>Reevaluates accepted engagements when one staff record's status changes.</summary>
sealed partial class FirmStaffStatusReevaluationReactor(ITenantDirectory tenants, IAggregateReader reader, FirmStaffViews staffViews,
    DirectoryReevaluationDiscovery discovery, IDomainEventReader events, ISourceFactResolver sources,
    IImmutableContentStore content)
    : IReactor,
        IReactorHandler<FirmStaffChangeRecorded>
{
    public const string WorkloadName = "FirmStaffStatusReevaluationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<FirmStaffChangeRecorded> context, CancellationToken ct)
    {
        await FirmStaffSource.VerifyAsync(sources, content, context.Source.Stream, context.Source.ResourceOffset,
            context.Trigger, ct).ConfigureAwait(false);
        if (!Uuid.TryParse(context.Source.Stream.Resource, null, out var staffMemberId) ||
            context.Source.Stream != new FirmStaffRecord(staffMemberId).Stream)
            throw new InvalidOperationException("Staff status reconciliation requires its authoritative record stream.");
        if (context.Trigger.ChangeKind != "status")
            return Result.Success;
        var record = await reader.HydrateAsync(new FirmStaffRecord(staffMemberId), ct).ConfigureAwait(false);
        var history = await FirmStaffHistory.ReadAsync(events, record, ct).ConfigureAwait(false);
        if (!history.Matches(context.Trigger))
            throw new InvalidOperationException("Staff status reconciliation requires its retained original record decision.");
        var changed = await staffViews.ReadAsync(context.Trigger, ct).ConfigureAwait(false);
        var seen = new HashSet<Uuid>();
        await foreach (var tenant in tenants.GetActiveTenantsAsync(ct).WithCancellation(ct).ConfigureAwait(false))
        {
            if (!Uuid.TryParse(tenant.Value, null, out var tenantId) || tenantId == Uuid.Empty)
                throw new InvalidOperationException("Registered assignment discovery requires canonical tenant identities.");
            if (seen.Add(tenantId))
            {
                Result reactionOutcome1;
                try
                {
                    reactionOutcome1 = await discovery.ReconcileStatusAsync(tenantId, context, changed, ct)
                        .ConfigureAwait(false);
                }
                catch (ReactionCommandFailedException exception)
                {
                    return Result.Failure(exception.Error);
                }
                if (!reactionOutcome1.IsSuccess)
                    return reactionOutcome1;
            }
        }

        return Result.Success;
    }
}
