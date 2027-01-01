using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Reactors;

/// <summary>Opens the per-version outcome owner from its committed canonical entry plan.</summary>
public sealed partial class TemplateVersionApplicationV4OpeningReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<MethodologyTemplateAppliedV4>
{
    public const string WorkloadName = "TemplateVersionApplicationOpeningV4";

    public ValueTask<Result> HandleAsync(IReactorContext<MethodologyTemplateAppliedV4> context, CancellationToken ct)
    {
        var source = context.Trigger;
        if (context.Source.Stream.Realm != source.TenantId.ToString() || source.Metadata.IsAudit ||
            !ReferenceEquals(source, context.Source.Event) || context.Source.Stream !=
                new TemplateApplication(source.TenantId, source.ProgramId, source.TemplateId, true).Stream)
            throw new InvalidOperationException("Version opening requires its exact bound canonical application source.");
        return bus.SendAsync(new OpenTemplateVersionApplicationV4(source.TenantId, source.ProgramId,
            source.TemplateId, source.TemplateVersion, NativeFactReference.Of(context.Source.Stream, source),
            context.Source.ResourceOffset, Uuid.CreateVersion5(source.Metadata.EventId, nameof(OpenTemplateVersionApplicationV4))), context, ct);
    }
}
