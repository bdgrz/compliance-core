using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
namespace Badger.Features.Work.Services;

/// <summary>Expected exact-source failures at result boundaries; cancellation remains untouched.</summary>
static class WorkDigestSourceFailures
{
    public static async ValueTask<Result<T>> ClassifyAsync<T>(Func<ValueTask<Result<T>>> operation)
    {
        try
        { return await operation().ConfigureAwait(false); }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<T>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact digest source cannot be verified: " + exception.Message,
                exception is ImmutableContentUnavailableException));
        }
    }
    public static async ValueTask<Result> ClassifyAsync(Func<ValueTask<Result>> operation)
    {
        try
        { return await operation().ConfigureAwait(false); }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact digest source cannot be verified: " + exception.Message,
                exception is ImmutableContentUnavailableException));
        }
    }
}
