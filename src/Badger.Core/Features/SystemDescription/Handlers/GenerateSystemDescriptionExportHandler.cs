using Cntryl.Portia;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.SystemDescription.Commands;
using Badger.Features.SystemDescription.Processes;
namespace Badger.Features.SystemDescription.Handlers;

/// <summary>The existing internal process request; no public lookup, delivery ticket or new trusted callback is introduced.</summary>
public sealed class GenerateSystemDescriptionExportHandler(SystemDescriptionExportProcess process) : IRequestHandler<GenerateSystemDescriptionExport>
{
    public ValueTask<Result> HandleAsync(IRequestContext<GenerateSystemDescriptionExport> context, CancellationToken ct) => process.ExecuteAsync(context, ct);
}
