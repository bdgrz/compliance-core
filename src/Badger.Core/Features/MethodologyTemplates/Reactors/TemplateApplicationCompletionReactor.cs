using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Reactors;

/// <summary>Releases parent version ordering after the exact child entry-owner completion.</summary>
public sealed partial class TemplateApplicationCompletionReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<TemplateVersionApplicationCompleted>
{
    public const string WorkloadName = "TemplateApplicationCompletionV1";

    public ValueTask<Result> HandleAsync(IReactorContext<TemplateVersionApplicationCompleted> context, CancellationToken ct)
    {
        var source = context.Trigger;
        if (source.ApplicationCommandId == Uuid.Empty)
            return ValueTask.FromResult(Result.Success);
        if (context.Source.Stream.Realm != source.TenantId.ToString() || source.Metadata.IsAudit ||
            !ReferenceEquals(source, context.Source.Event) || context.Source.Stream != new TemplateVersionApplication(
                source.TenantId, source.ProgramId, source.TemplateId, source.TemplateVersion).Stream)
            throw new InvalidOperationException("Parent completion requires its exact bound version-owner source.");
        return bus.SendAsync(new RecordTemplateApplicationCompleted(source.TenantId, source.ProgramId,
            source.TemplateId, source.TemplateVersion, NativeFactReference.Of(context.Source.Stream, source),
            context.Source.ResourceOffset, Uuid.CreateVersion5(source.Metadata.EventId, nameof(RecordTemplateApplicationCompleted))), context, ct);
    }
}
