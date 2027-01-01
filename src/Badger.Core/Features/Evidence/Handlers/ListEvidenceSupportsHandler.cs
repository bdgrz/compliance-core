using Cntryl.Portia;
using Badger.Features.Evidence.Models;
using Badger.Features.Evidence.Queries;
using Badger.Features.Evidence.Services;

namespace Badger.Features.Evidence.Handlers;

sealed class ListEvidenceSupportsHandler(EvidenceSupportStatusRead read)
    : IRequestHandler<ListEvidenceSupports, Page<EvidenceSupportStatusView>>
{
    public ValueTask<Result<Page<EvidenceSupportStatusView>>> HandleAsync(IRequestContext<ListEvidenceSupports> context,
        CancellationToken ct) => read.ListAsync(context, context.Request, ct);
}
