using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.MethodologyTemplates.Events;
namespace Badger.Features.MethodologyTemplates.Projections;

public interface IMethodologyTemplateDirectoryProjection : IProjectionStore
{
    ValueTask ApplyAsync(MethodologyTemplateVersionPublished fact, CancellationToken ct = default);
    ValueTask ApplyAsync(MethodologyTemplateVersionPublishedV4 fact, CancellationToken ct = default);
}
