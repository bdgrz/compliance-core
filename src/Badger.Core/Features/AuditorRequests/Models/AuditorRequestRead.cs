using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Services;
using Badger.Features.Controls.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Tenants.Aggregates;
namespace Badger.Features.AuditorRequests.Models;

static class AuditorRequestRead
{
    public static async ValueTask<Result<T>> ClassifyAsync<T>(Func<ValueTask<Result<T>>> read)
    {
        try
        { return await read().ConfigureAwait(false); }
        catch (ImmutableContentIntegrityException exception)
        {
            return Result<T>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact auditor-request source cannot be verified: " + exception.Message,
                exception is ImmutableContentUnavailableException));
        }
    }

    public static RequestError Missing() => new(RequestErrorKind.NotFound, "The auditor request was not found.");
    public static RequestError InvalidIdentity() => new(RequestErrorKind.Validation,
        "Tenant, program and the selected record identities are required.");
}
