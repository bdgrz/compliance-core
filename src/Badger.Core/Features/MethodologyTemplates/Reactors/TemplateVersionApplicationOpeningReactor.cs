using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Reactors;

/// <summary>Opens one per-version outcome record from the application's committed entry plan.</summary>
public sealed partial class TemplateVersionApplicationOpeningReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<MethodologyTemplateApplied>
{
    public const string WorkloadName = "TemplateVersionApplicationOpeningV1";

    public ValueTask<Result> HandleAsync(IReactorContext<MethodologyTemplateApplied> context, CancellationToken ct)
    {
        var source = context.Trigger;
        if (context.Source.Stream.Realm != source.TenantId.ToString() ||
            context.Source.Stream != new TemplateApplication(source.TenantId, source.Header.ProgramId, source.SubjectId).Stream ||
            source.Metadata.IsAudit || !ReferenceEquals(source, context.Source.Event))
            throw new InvalidOperationException("Application opening requires its exact bound committed tenant source.");
        return bus.SendAsync(new OpenTemplateVersionApplication(source.TenantId, source.Header.ProgramId,
            source.Header.TemplateId, source.Header.TemplateVersionNumber, NativeFactReference.Of(context.Source.Stream, source),
            context.Source.ResourceOffset, Uuid.CreateVersion5(source.Metadata.EventId, nameof(OpenTemplateVersionApplication))),
            context, ct);
    }
}
