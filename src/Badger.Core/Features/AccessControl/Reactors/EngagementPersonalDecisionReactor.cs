using Cntryl.Portia;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.Retention.Models;
namespace Badger.Features.AccessControl.Reactors;
/// <summary>
///     Starts <c>EngagementPersonalDecisionProcess</c> from a committed personal decision admission. The process
///     record, with its frozen intent, exists before the source checkpoint advances; the sweep resumes it if this
///     reactor stops.
/// </summary>
sealed partial class EngagementPersonalDecisionReactor(ProcessRootReaction process, ISourceFactResolver sources, IImmutableContentStore content)
    : IReactor,
        IReactorHandler<EngagementPersonalDecisionAdmitted>
{
    public const string WorkloadName = "EngagementPersonalDecisionV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<EngagementPersonalDecisionAdmitted> context,
        CancellationToken ct)
    {
        await EngagementNativeSource.VerifyAsync(sources, content, context.Source.Stream,
            context.Source.ResourceOffset, context.Trigger, ct).ConfigureAwait(false);
        _ = await process.StartAsync(EngagementPersonalDecisionEffects.ProcessName, context,
            context.Trigger.Intent, [], $"reactor:{WorkloadName}", ct).ConfigureAwait(false);
        return Result.Success;
    }
}
