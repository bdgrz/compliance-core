using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.History;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.Work.Services;
using Badger.Features.Work.Commands;
using Badger.Features.Work.Models;
namespace Badger.Features.Work.Handlers;

/// <summary>Current platform authorization runs before selected native admission and original-result recovery.</summary>
public sealed class AuthorizeWorkDigestUnknownRetryHandler(WorkDigestRetryOperations operations)
    : IRequestHandler<AuthorizeWorkDigestUnknownRetry, WorkDigestDispatchStatusView>
{
    public ValueTask<Result<WorkDigestDispatchStatusView>> HandleAsync(
        IRequestContext<AuthorizeWorkDigestUnknownRetry> context, CancellationToken ct) =>
        WorkDigestSourceFailures.ClassifyAsync(() => operations.AuthorizeAsync(context, ct));
}
