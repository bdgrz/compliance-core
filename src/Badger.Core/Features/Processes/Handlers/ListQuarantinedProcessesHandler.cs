using Badger.Features.Processes.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Processes.Queries;

namespace Badger.Features.Processes.Handlers;

public sealed class ListQuarantinedProcessesHandler(IQuarantinedProcessReader processes, ProcessCatalog catalog)
    : IRequestHandler<ListQuarantinedProcesses, Page<QuarantinedProcessView>>
{
    const int DefaultLimit = 50;
    const int MaximumLimit = 200;

    public async ValueTask<Result<Page<QuarantinedProcessView>>> HandleAsync(
        IRequestContext<ListQuarantinedProcesses> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.Limit is < 1 or > MaximumLimit)
            return Invalid("The quarantined process limit must be between 1 and 200.");
        var kinds = catalog.Definitions.Select(static definition => definition.Name)
            .Where(name => request.ProcessKind is null || name == request.ProcessKind)
            .Order(StringComparer.Ordinal).ToArray();
        if (kinds.Length == 0)
            return Invalid("The process kind is not registered.");
        // A cursor names the kind being read and, after the separator, where its last page ended.
        var cursor = request.Cursor?.Split('|', 2);
        var index = cursor is null ? 0 : Array.IndexOf(kinds, cursor[0]);
        if (index < 0 || cursor is { Length: not 2 })
            return Invalid("The quarantined process cursor is invalid.");
        QuarantinedProcessPage page;
        try
        {
            page = await processes.ScanQuarantinedAsync(kinds[index], cursor is null || cursor[1].Length == 0 ? null : cursor[1],
                request.Limit ?? DefaultLimit, ct).ConfigureAwait(false);
        }
        catch (FormatException)
        {
            return Invalid("The quarantined process cursor is invalid.");
        }

        var next = page.Cursor is { } after ? $"{kinds[index]}|{after}"
            : index + 1 < kinds.Length ? $"{kinds[index + 1]}|" : null;
        return Result<Page<QuarantinedProcessView>>.Success(new(
            [.. page.Records.Select(static record => new QuarantinedProcessView(record.Key.ProcessKind, record.Key.Realm,
                record.Key.RootOperationId, record.Key.SourceId, record.Version, record.Quarantine?.At, record.Attempts,
                record.Note))], next));
    }

    static Result<Page<QuarantinedProcessView>> Invalid(string message) =>
        Result<Page<QuarantinedProcessView>>.Failure(new RequestError(RequestErrorKind.Validation, message));
}
