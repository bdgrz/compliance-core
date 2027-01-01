using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Models;
using Badger.Features.Providers.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Reactors;
/// <summary>
///     Starts <c>ProviderReviewProcess</c> from a committed review admission. The process record, with its frozen
///     intent, exists before the source checkpoint advances; the sweep resumes it if this reactor stops.
/// </summary>
sealed partial class ProviderReviewReactor(global::Badger.Features.Processes.Processes.ProcessRootReaction process)
    : IReactor,
        IReactorHandler<ProviderReviewRequested>
{
    public const string WorkloadName = "ProviderReviewV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<ProviderReviewRequested> context, CancellationToken ct)
    {
        _ = await process.StartAsync(ProviderReviewEffects.ProcessName, context, context.Trigger.Intent, [],
            $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
