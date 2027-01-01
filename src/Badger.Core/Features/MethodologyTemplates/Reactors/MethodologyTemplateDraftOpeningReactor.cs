using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Reactors;

/// <summary>Opens the separate draft after the template line commits its start.</summary>
public sealed partial class MethodologyTemplateDraftOpeningReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<MethodologyTemplateDraftStarted>
{
    public const string WorkloadName = "MethodologyTemplateDraftOpeningV1";

    public ValueTask<Result> HandleAsync(IReactorContext<MethodologyTemplateDraftStarted> context, CancellationToken ct)
    {
        var started = context.Trigger;
        if (started.TemplateId == Uuid.Empty || started.DraftId == Uuid.Empty ||
            context.Source.Stream != new MethodologyTemplate(started.TemplateId).Stream ||
            started.Metadata.IsAudit || !ReferenceEquals(started, context.Source.Event))
            throw new InvalidOperationException("Draft opening requires the exact committed template line start.");
        return bus.SendAsync(new OpenMethodologyTemplateDraft(started.TemplateId, started.DraftId,
            NativeFactReference.Of(context.Source.Stream, started), context.Source.ResourceOffset,
            Uuid.CreateVersion5(started.Metadata.EventId, nameof(OpenMethodologyTemplateDraft))), context, ct);
    }
}
