using System.Globalization;
using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Processes;
using Badger.Features.AccessControl.Readers;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.Models;
using Badger.Features.Operations.Processes;
using Badger.Features.Operations.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Contracts;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Events;
using Badger.Features.AuditPopulations.Events;
using Badger.Features.Operations.Aggregates;
using Badger.Features.Operations.Commands;
using Badger.Features.Operations.Events;
using Badger.Features.Proofs.Models;
namespace Badger.Features.Operations.Reactors;
/// <summary>
///     Settles the calendar from a period fact that ended a range: a canceled amendment or rejected opening releases
///     only its pending reservation (or fences it if it was never granted), and a frozen close releases the exact
///     live reservation named by the close fact. The period fact is committed first, so a delayed apply always meets
///     the fence before any release. Each settlement is a deterministic effect of its source fact, so a restarted
///     reactor replays the same command. An unreadable period or intent is a transient failure, never a release.
/// </summary>
sealed partial class TypeIIRangeReleaseReactor(IRequestBus bus,
    IImmutableContentStore content)
    : IReactor,
        IReactorHandler<TypeIIPeriodAmendmentCanceled>, IReactorHandler<TypeIIPeriodOpeningRejected>,
        IReactorHandler<ObservationPeriodCloseFrozen>
{
    public const string WorkloadName = "TypeIIRangeReleaseV1";

    public ValueTask<Result> HandleAsync(IReactorContext<TypeIIPeriodAmendmentCanceled> context, CancellationToken ct) =>
        SettleAsync(context, context.Trigger.Operation.RootOperationId, context.Trigger.Intent,
            context.Trigger.Operation.Episode, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<TypeIIPeriodOpeningRejected> context, CancellationToken ct) =>
        SettleAsync(context, context.Trigger.Operation.RootOperationId, context.Trigger.Intent,
            context.Trigger.Operation.Episode, ct);

    public ValueTask<Result> HandleAsync(IReactorContext<ObservationPeriodCloseFrozen> context, CancellationToken ct) =>
        SettleAsync(context, context.Trigger.CalendarAuthorizationId, context.Trigger.CalendarIntent, "initial", ct);

    async ValueTask<Result> SettleAsync(IReactorContext context, Uuid operationId, ImmutableContentRef intentReference,
        string episode, CancellationToken ct)
    {
        var realm = context.Source.Stream.Realm;
        TypeIIRangeIntent intent;
        try
        {
            intent = await TypeIIRangeContent.ReadIntentAsync(content, realm, intentReference, ct)
                .ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException exception)
        {
            throw new ReactionCommandFailedException(new RequestError(RequestErrorKind.Conflict,
                "The frozen range intent cannot be verified.", exception is ImmutableContentUnavailableException));
        }

        var tenant = Uuid.Parse(realm, CultureInfo.InvariantCulture);
        var source = NativeFactReference.Of(context.Source.Stream, context.Source.Event);
        var settled = await bus.SendAsync(new SettleTypeIIPeriodRange(TypeIIRangeEffects.ReceiverCommandId(
            source.EventId, nameof(SettleTypeIIPeriodRange), episode), source,
            new TypeIIObservationCalendar(tenant, intent.ProgramId).Stream, operationId,
            TypeIIRangeEffects.Generation, null, intentReference, intent.PeriodId), context, ct)
            .ConfigureAwait(false);
        if (!settled.IsSuccess)
            throw new ReactionCommandFailedException(settled.Error!);
        return Result.Success;
    }
}
