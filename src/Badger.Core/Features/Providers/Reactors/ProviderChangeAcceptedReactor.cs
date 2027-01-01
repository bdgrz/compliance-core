using Cntryl.Portia;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Providers.Aggregates;
using Badger.Features.Providers.Events;
namespace Badger.Features.Providers.Reactors;
/// <summary>Starts the provider name-change process from each accepted provider change.</summary>
public sealed partial class ProviderChangeAcceptedReactor(NamedRecordReactions reactions)
    : IReactor,
      IReactorHandler<ProviderChangeAccepted>
{
    /// <inheritdoc/>
    public async ValueTask<Result> HandleAsync(IReactorContext<ProviderChangeAccepted> context, CancellationToken ct)
    {
        await reactions.StartAsync(ProviderNames.Descriptor, context, context.Trigger, "ProviderChangeAcceptedReactor", ct);
        return Result.Success;
    }
}
