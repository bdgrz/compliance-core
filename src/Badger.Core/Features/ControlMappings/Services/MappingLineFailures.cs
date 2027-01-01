using Cntryl.Portia;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.ControlMappings.Services;

static class MappingLineFailures
{
    public static async ValueTask<Result<T>> ExecuteAsync<T>(Func<ValueTask<Result<T>>> action, CancellationToken ct)
    {
        try
        { return await action().ConfigureAwait(false); }
        catch (ImmutableContentIntegrityException exception)
        {
            ct.ThrowIfCancellationRequested();
            return Result<T>.Failure(Error(exception));
        }
    }
    public static async ValueTask<Result> ExecuteAsync(Func<ValueTask<Result>> action, CancellationToken ct)
    {
        try
        { return await action().ConfigureAwait(false); }
        catch (ImmutableContentIntegrityException exception)
        {
            ct.ThrowIfCancellationRequested();
            return Result.Failure(Error(exception));
        }
    }
    static RequestError Error(ImmutableContentIntegrityException exception) => new(RequestErrorKind.Conflict,
        "The exact control mapping content cannot be verified: " + exception.Message,
        isTransient: exception is ImmutableContentUnavailableException);
}
