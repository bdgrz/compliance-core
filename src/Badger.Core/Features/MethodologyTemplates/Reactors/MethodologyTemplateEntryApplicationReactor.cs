using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Commands;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.NativeOperations.Models;

namespace Badger.Features.MethodologyTemplates.Reactors;

/// <summary>Maps the committed immutable plan to one stable command per changed or new entry.</summary>
public sealed partial class MethodologyTemplateEntryApplicationReactor(IRequestBus bus)
    : IReactor,
        IReactorHandler<MethodologyTemplateAppliedV4>
{
    public const string WorkloadName = "MethodologyTemplateEntryApplicationV1";

    public async ValueTask<Result> HandleAsync(IReactorContext<MethodologyTemplateAppliedV4> context, CancellationToken ct)
    {
        var source = context.Trigger;
        if (context.Source.Stream.Realm != source.TenantId.ToString() || source.Metadata.IsAudit ||
            context.Source.Stream != new TemplateApplication(source.TenantId, source.ProgramId, source.TemplateId, true).Stream ||
            !ReferenceEquals(source, context.Source.Event))
            throw new InvalidOperationException("Entry application requires its exact committed canonical application source.");
        foreach (var key in source.EntriesToCreate.Concat(source.EntriesToPropose))
        {
            var result = await bus.SendAsync(new ApplyMethodologyTemplateEntry(source.TenantId, source.ProgramId,
                source.TemplateId, source.TemplateVersion, key, NativeFactReference.Of(context.Source.Stream, source),
                context.Source.ResourceOffset, Uuid.CreateVersion5(source.Metadata.EventId, "apply-template-entry:" + key)),
                context, ct).ConfigureAwait(false);
            if (!result.IsSuccess)
                return result;
        }
        return Result.Success;
    }
}
