using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Content.Contracts;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Content.Persistence;
namespace Badger.Features.AccessControl.Processes;

/// <summary>
///     What the root-fact reactors of the administrator transition share: read the frozen intent of the guard fact,
///     start the ordered process only when the fact's transition kind belongs to the reactor, and drive it.
/// </summary>
static class AdministratorTransitionReactions
{
    public static async ValueTask StartAsync(ProcessRootReaction process, IImmutableContentStore content,
        IReactorContext context, ITenantManagerGuardFact fact, Func<AdministratorTransitionKind, bool> selects,
        string worker, CancellationToken ct)
    {
        var intent = await content.ReadJsonAsync<AdministratorTransitionIntent>(context.Source.Stream.Realm, fact.Intent, ct)
            .ConfigureAwait(false);
        if (!selects(intent.TransitionKind))
            return;
        await process.StartAsync(AdministratorTransitionProcess.Name, context, fact.Intent, [], worker, ct)
            .ConfigureAwait(false);
    }
}
