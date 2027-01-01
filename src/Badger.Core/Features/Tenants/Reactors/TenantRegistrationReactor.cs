using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Providers.Projections;
using Badger.Features.Tenants.Commands;
using Badger.Features.Tenants.Events;
using Badger.Features.Tenants.Models;
using Badger.Features.Work.Authorizers;
namespace Badger.Features.Tenants.Reactors;
/// <summary>
///     Starts the slug claims a tenant fact causes, and invites the first administrator. The tenant fact already
///     records its owner, so no separate owner relationship is registered. Every claim is the exact logical
///     operation its source fact causes, so a replay reuses it.
/// </summary>
public sealed partial class TenantRegistrationReactor(
    IRequestBus bus)
    : IReactor,
      IReactorHandler<TenantRegistered>,
      IReactorHandler<TenantSlugChangeRequested>,
      IReactorHandler<TenantSlugChanged>,
      IReactorHandler<TenantSlugSurrenderRequested>
{
    public async ValueTask<Result> HandleAsync(IReactorContext<TenantRegistered> context, CancellationToken ct)
    {
        var reactionOutcome1 = await bus.SendAsync(
            TenantSlugEffects.Register(context.Trigger.Metadata.EventId, context.Trigger.TenantId,
                context.Trigger.Slug), context, ct);
        if (!reactionOutcome1.IsSuccess)
            return reactionOutcome1;
        if (!context.Trigger.CreatorIsAdministrator &&
            context.Trigger.FirstAdministratorEmail is { } email)
        // The tenant fixes the invitation id, so a replay is an exact retry of the same invitation.
        {
            var reactionOutcome2 = await bus.SendAsync(new InviteTenantMember(
                TenantInvitationIds.FirstAdministratorOf(context.Trigger.TenantId), context.Trigger.TenantId, email,
                "client_personnel", Administrator: true),
                context, ct);
            if (!reactionOutcome2.IsSuccess)
                return reactionOutcome2;
        }

        return Result.Success;
    }

    public ValueTask<Result> HandleAsync(IReactorContext<TenantSlugSurrenderRequested> context, CancellationToken ct) =>
        bus.SendAsync(
            TenantSlugEffects.Surrender(context.Trigger.Metadata.EventId, context.Trigger.TenantId,
                context.Trigger.Slug), context, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<TenantSlugChangeRequested> context, CancellationToken ct) =>
        bus.SendAsync(
            TenantSlugEffects.Register(context.Trigger.Metadata.EventId, context.Trigger.TenantId,
                context.Trigger.NewSlug), context, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<TenantSlugChanged> context, CancellationToken ct) =>
        bus.SendAsync(
            TenantSlugEffects.Surrender(context.Trigger.Metadata.EventId, context.Trigger.TenantId,
                context.Trigger.OldSlug), context, ct);
}
