using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Contracts;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Content.Persistence;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Tenants.Events;
namespace Badger.Features.Tenants.Reactors;
/// <summary>
///     Starts the delivery process of an invitation from its fact: freezes the one immutable effect payload, makes the
///     durable process record exist before the checkpoint can advance, and drives it. It replaces the reactor that
///     sent mail and wrote the outcome straight back into the invitation stream.
/// </summary>
public sealed partial class TenantInvitationDeliveryProcessReactor(ProcessRootReaction process, IImmutableContentStore content)
    : IReactor,
      IReactorHandler<TenantMemberInvited>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantMemberInvited> context, CancellationToken ct)
    {
        var invited = context.Trigger;
        var payload = await content.WriteJsonAsync(context.Source.Stream.Realm,
            Uuid.CreateVersion5(invited.InvitationId, TenantInvitationDeliveryPayload.Schema),
            TenantInvitationDeliveryPayload.Schema, TenantInvitationDeliveryPayload.Of(invited), ct)
            .ConfigureAwait(false);
        await process.StartAsync(TenantInvitationDeliveryProcess.Name, context, payload, [],
            nameof(TenantInvitationDeliveryProcessReactor), ct).ConfigureAwait(false);
        return Result.Success;
    }
}
