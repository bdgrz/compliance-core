using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Remediation.Models;
using Badger.Features.Remediation.Queries;
using Badger.Features.Remediation.Readers;
namespace Badger.Features.Remediation.Handlers;

/// <summary>Reads one finding composed from its own owner streams.</summary>
public sealed class GetFindingHandler(FindingReader findings, TimeProvider clock)
    : IRequestHandler<GetFinding, FindingView>
{
    public async ValueTask<Result<FindingView>> HandleAsync(IRequestContext<GetFinding> context, CancellationToken ct)
    {
        var request = context.Request;
        return await findings.ReadOneAsync(request.TenantId, request.ProgramId, request.FindingId, clock.GetUtcNow(), ct)
            .ConfigureAwait(false);
    }
}
