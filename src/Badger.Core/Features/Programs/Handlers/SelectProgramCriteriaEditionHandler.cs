using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Commands;
using Badger.Features.Programs.Services;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Cntryl.Portia;
namespace Badger.Features.Programs.Handlers;

public sealed class SelectProgramCriteriaEditionHandler(ProgramOperations operations)
    : IRequestHandler<SelectProgramCriteriaEdition>
{
    public ValueTask<Result> HandleAsync(IRequestContext<SelectProgramCriteriaEdition> context,
        CancellationToken ct) => operations.SelectAsync(context, ct);
}
