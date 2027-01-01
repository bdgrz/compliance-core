using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Queries;
using Badger.Features.Evidence.Services;

namespace Badger.Features.Evidence.Handlers;

sealed class GetEvidenceSupportHandler(EvidenceSupportStatusRead read)
    : IRequestHandler<GetEvidenceSupport, EvidenceSupportStatusView>
{
    public ValueTask<Result<EvidenceSupportStatusView>> HandleAsync(IRequestContext<GetEvidenceSupport> context,
        CancellationToken ct) => read.GetAsync(context, context.Request.TenantId, context.Request.ProgramId,
            context.Request.EvidenceSupportId, ct);
}
