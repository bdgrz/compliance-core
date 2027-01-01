using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Services;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Tenants.Events;
namespace Badger.Features.Tenants.Reactors;
/// <summary>
///     Carries each answer of the slug owner back to the tenant it answers. Every answer is the exact logical
///     operation its source fact causes; the tenant treats a replayed or late answer as a terminal no-op, so this
///     reactor never fails on a stale outcome and the global checkpoint always advances.
/// </summary>
public sealed partial class TenantSlugReactor(
    IRequestBus bus)
    : IReactor,
      IReactorHandler<TenantSlugRegistered>,
      IReactorHandler<TenantSlugRegistrationRejected>,
      IReactorHandler<TenantSlugSurrendered>,
      IReactorHandler<TenantSlugSurrenderRejected>
{
    public ValueTask<Result> HandleAsync(IReactorContext<TenantSlugRegistered> context, CancellationToken ct) =>
        bus.SendAsync(TenantSlugEffects.Confirm(context.Trigger.Metadata.EventId, context.Trigger.TenantId,
            context.Trigger.Slug), context, ct);

    public ValueTask<Result> HandleAsync(
        IReactorContext<TenantSlugRegistrationRejected> context,
        CancellationToken ct) => bus.SendAsync(TenantSlugEffects.Reject(context.Trigger.Metadata.EventId,
        context.Trigger.TenantId, context.Trigger.Slug), context, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<TenantSlugSurrendered> context, CancellationToken ct) =>
        bus.SendAsync(TenantSlugEffects.ConfirmSurrender(context.Trigger.Metadata.EventId,
            context.Trigger.TenantId, context.Trigger.Slug), context, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<TenantSlugSurrenderRejected> context, CancellationToken ct) =>
        bus.SendAsync(TenantSlugEffects.RejectSurrender(context.Trigger.Metadata.EventId,
            context.Trigger.TenantId, context.Trigger.Slug), context, ct);
}
