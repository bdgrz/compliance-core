using Cntryl.Portia;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.AuditPackages.Aggregates;
using Badger.Features.AuditPackages.Events;
using Badger.Features.AuditPackages.Processes;
namespace Badger.Features.AuditPackages.Reactors;
/// <summary>Durably starts the accepted package process before the source checkpoint can advance.</summary>
sealed partial class AuditPackageDeliveryAdmissionReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<AuditPackageDeliveryAdmitted>
{
    public const string WorkloadName = "AuditPackageDeliveryAdmissionV1";
    public async ValueTask<Result> HandleAsync(IReactorContext<AuditPackageDeliveryAdmitted> context, CancellationToken ct)
    {
        _ = await process.StartAsync(AuditPackageDeliveryRecordingProcess.Name, context, context.Trigger.Intent,
            [new AuditPackageDelivery(context.Trigger.TenantId, context.Trigger.SubjectId, context.Trigger.PackageVersion,
                context.Trigger.Operation.LogicalId).Stream.ToString()],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
