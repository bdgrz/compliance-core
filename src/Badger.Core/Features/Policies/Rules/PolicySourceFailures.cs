using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Content.Services;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Policies.Aggregates;
namespace Badger.Features.Policies.Rules;

/// <summary>Maps only expected immutable-source failures at the bounded Policy consumer result boundary.</summary>
static class PolicySourceFailures
{
    public static async ValueTask<Result<T>> ClassifyAsync<T>(Func<ValueTask<Result<T>>> read)
    {
        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<T>.Failure(PolicyReadFailure.Of(error));
        }
    }

    public static async ValueTask<Result> ClassifyAsync(Func<ValueTask<Result>> read)
    {
        try
        {
            return await read().ConfigureAwait(false);
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result.Failure(PolicyReadFailure.Of(error));
        }
    }
}
