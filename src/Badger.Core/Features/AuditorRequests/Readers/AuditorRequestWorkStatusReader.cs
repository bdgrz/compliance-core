using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Content.Services;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Work.Commands;
namespace Badger.Features.AuditorRequests.Readers;

/// <summary>Derives status from verified request content and independent response owners.</summary>
sealed class AuditorRequestWorkStatusReader(AuditorRequestReader requests)
{
    public async ValueTask<Result<string>> ReadAsync(Uuid tenantId, Uuid programId, Uuid requestId, DateOnly asOf,
        CancellationToken ct = default)
    {
        try
        {
            var snapshot = await requests.ReadAsync(tenantId, programId, requestId, ct).ConfigureAwait(false);
            return Result<string>.Success(snapshot.View is not { } view ? "missing" :
                AuditorRequestReader.WorkStatus(snapshot.Owner, view.Responses, view.DueOn, asOf));
        }
        catch (Badger.Features.Content.Services.ImmutableContentIntegrityException error)
        {
            return Result<string>.Failure(new RequestError(RequestErrorKind.Conflict,
                $"The request work status cannot be verified: {error.Message}", error is Badger.Features.Content.Services.ImmutableContentUnavailableException));
        }
    }
}
