using Cntryl.Portia;
using Badger.Features.Content.Contracts;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Remediation.Aggregates;
using Badger.Features.Remediation.Commands;
using Badger.Features.Remediation.Events;
using Badger.Features.Remediation.Services;
using Badger.Features.SourceFacts.Contracts;
namespace Badger.Features.Remediation.Reactors;

/// <summary>Reports committed action completions and cancellations to the finding that admitted them.</summary>
public sealed partial class CorrectiveActionOutcomeReactor(IRequestBus bus,
    ISourceFactResolver sources, IImmutableContentStore content)
    : IReactor,
        IReactorHandler<CorrectiveActionCompletedV2>, IReactorHandler<CorrectiveActionCancelled>
{
    public const string WorkloadName = "CorrectiveActionOutcomeV1";

    public ValueTask<Result> HandleAsync(IReactorContext<CorrectiveActionCompletedV2> context, CancellationToken ct) =>
        ReportAsync(context, context.Trigger.TenantId, context.Trigger.ProgramId, context.Trigger.FindingId,
            context.Trigger.ActionId, "completed", ct);

    public ValueTask<Result> HandleAsync(IReactorContext<CorrectiveActionCancelled> context, CancellationToken ct) =>
        ReportAsync(context, context.Trigger.TenantId, context.Trigger.ProgramId, context.Trigger.FindingId,
            context.Trigger.ActionId, "cancelled", ct);

    async ValueTask<Result> ReportAsync<TEvent>(IReactorContext<TEvent> context, Uuid tenant, Uuid program,
        Uuid finding, Uuid action, string outcome, CancellationToken ct) where TEvent : DomainEvent
    {
        var expected = new CorrectiveAction(tenant, program, finding, action).Stream;
        var sourceVerification = await FindingReactorSources.VerifyAsync(sources, content, context,
            expected, ct).ConfigureAwait(false);
        if (!sourceVerification.IsSuccess)
            return sourceVerification;
        return await bus.SendAsync(new RecordCorrectiveActionOutcome(
            Uuid.CreateVersion5(context.Trigger.Metadata.EventId, nameof(RecordCorrectiveActionOutcome)), tenant,
            program, finding, action, outcome, NativeFactReference.Of(expected, context.Trigger),
            context.Source.ResourceOffset), context, ct).ConfigureAwait(false);
    }
}
