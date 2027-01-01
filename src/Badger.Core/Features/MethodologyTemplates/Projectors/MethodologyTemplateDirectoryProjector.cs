using Cntryl.Portia;
using Badger.Features.MethodologyTemplates.Aggregates;
using Badger.Features.MethodologyTemplates.Readers;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.MethodologyTemplates.Events;
using Badger.Features.MethodologyTemplates.Projections;
namespace Badger.Features.MethodologyTemplates.Projectors;

public sealed partial class MethodologyTemplateDirectoryProjector(IMethodologyTemplateDirectoryProjection projection)
    : IProjector,
        IProjectorHandler<MethodologyTemplateVersionPublished>, IProjectorHandler<MethodologyTemplateVersionPublishedV4>
{
    public async ValueTask<Result> HandleAsync(IProjectorContext<MethodologyTemplateVersionPublished> context,
        CancellationToken ct)
    {
        var fact = context.Trigger;
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }
    public async ValueTask<Result> HandleAsync(IProjectorContext<MethodologyTemplateVersionPublishedV4> context, CancellationToken ct)
    {
        var fact = context.Trigger;
        if (fact.TemplateId == Uuid.Empty || context.Source.Stream !=
            new MethodologyTemplate(fact.TemplateId).Stream ||
            fact.Metadata.IsAudit || !ReferenceEquals(fact, context.Source.Event))
            throw new InvalidOperationException("A publication directory update requires its exact committed platform line source.");
        await projection.ApplyAsync(fact, ct).ConfigureAwait(false);
        return Result.Success;
    }
}
