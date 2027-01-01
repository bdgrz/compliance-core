using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>
///     Reconciles the assignees of every newly recorded acceptance or staff assignment against the directory status
///     changes that already happened, so an assignment accepted after a status change is denied like an earlier one.
/// </summary>
sealed partial class AcceptedStaffDirectoryReconciliationReactor(DirectoryReevaluationDiscovery discovery)
    : IReactor,
        IReactorHandler<ServiceEngagementAcceptanceRecorded>,
        IReactorHandler<ServiceEngagementStaffAssigned>
{
    public const string WorkloadName = "AcceptedStaffDirectoryReconciliationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ServiceEngagementAcceptanceRecorded> context, CancellationToken ct)
    {
        Verify(context, context.Trigger.TenantId, context.Trigger.Operation.Owner);
        return await (discovery.ReconcileAcceptanceAsync(context, context.Trigger, ct)).ConfigureAwait(false);
    }

    public async ValueTask<Result> HandleAsync(IReactorContext<ServiceEngagementStaffAssigned> context, CancellationToken ct)
    {
        Verify(context, context.Trigger.TenantId, context.Trigger.Operation.Owner);
        return await (discovery.ReconcileAcceptanceAsync(context, context.Trigger, ct)).ConfigureAwait(false);
    }

    static void Verify(IReactorContext context, Uuid tenantId, EventStreamAddress owner)
    {
        if (context.Source.Stream.Realm != tenantId.ToString() || context.Source.Stream != owner ||
            owner.Area != ServiceEngagementIndependence.Area)
            throw new InvalidOperationException(
                "Accepted staff reconciliation requires its bound authoritative engagement stream.");
    }
}
