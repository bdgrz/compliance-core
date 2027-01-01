using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Events;
namespace Badger.Features.Operations.Reactors;
/// <summary>
///     Starts <c>TypeIIRangeProcess</c> from a committed opening or amendment acceptance. The process record exists
///     before the source checkpoint advances; the sweep resumes it if this reactor stops. The intent is already
///     persisted on the period, so the calendar is touched only after it.
/// </summary>
sealed partial class TypeIIRangeReactor(ProcessRootReaction process)
    : IReactor,
        IReactorHandler<TypeIIPeriodOpeningAccepted>, IReactorHandler<TypeIIPeriodAmendmentAccepted>
{
    public const string WorkloadName = "TypeIIRangeV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<TypeIIPeriodOpeningAccepted> context, CancellationToken ct)
    {
        _ = await process.StartAsync(TypeIIRangeEffects.ProcessName, context, context.Trigger.Intent, [],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
    public async ValueTask<Result> HandleAsync(IReactorContext<TypeIIPeriodAmendmentAccepted> context, CancellationToken ct)
    {
        _ = await process.StartAsync(TypeIIRangeEffects.ProcessName, context, context.Trigger.Intent, [],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
