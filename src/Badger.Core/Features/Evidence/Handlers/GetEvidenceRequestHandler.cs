using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Processes.Processes;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Evidence.Queries;
using Badger.Features.Evidence.Readers;
namespace Badger.Features.Evidence.Handlers;

/// <summary>Reads one evidence request from its own owner stream.</summary>
public sealed class GetEvidenceRequestHandler(EvidenceRequestReader requests)
    : IRequestHandler<GetEvidenceRequest, EvidenceRequestView>
{
    public async ValueTask<Result<EvidenceRequestView>> HandleAsync(IRequestContext<GetEvidenceRequest> context,
        CancellationToken ct)
    {
        var request = context.Request;
        return await requests.ReadViewAsync(request.TenantId, request.ProgramId, request.EvidenceRequestId, ct)
            .ConfigureAwait(false) is { } found
            ? Result<EvidenceRequestView>.Success(found)
            : Result<EvidenceRequestView>.Failure(new RequestError(RequestErrorKind.NotFound,
                "The evidence request was not found."));
    }
}
