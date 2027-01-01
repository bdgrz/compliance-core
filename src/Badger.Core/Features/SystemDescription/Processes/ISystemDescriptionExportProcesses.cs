using Cntryl.Portia;
using Badger.Features.SystemDescription.Aggregates;
namespace Badger.Features.SystemDescription.Processes;

public interface ISystemDescriptionExportProcesses
{
    Task<SystemDescriptionExportProcessRecord?> ReadAsync(Uuid tenant, Uuid processId, Uuid commandId, CancellationToken ct);
    Task<Result<SystemDescriptionExportProcessRecord>> AcceptIfAbsentAsync(SystemDescriptionExportProcessRecord candidate, CancellationToken ct);
    Task<Result<SystemDescriptionExportProcessRecord>> ReplaceAsync(SystemDescriptionExportProcessRecord expected, SystemDescriptionExportProcessRecord replacement, CancellationToken ct);
}
