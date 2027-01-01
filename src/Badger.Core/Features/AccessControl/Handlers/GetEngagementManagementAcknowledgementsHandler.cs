using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Reads the materialized management acknowledgements of one engagement from their own owners.</summary>
public sealed class GetEngagementManagementAcknowledgementsHandler(EngagementPersonalDecisionViews views)
    : IRequestHandler<GetEngagementManagementAcknowledgements, IReadOnlyList<EngagementManagementAcknowledgementView>>
{
    public async ValueTask<Result<IReadOnlyList<EngagementManagementAcknowledgementView>>> HandleAsync(
        IRequestContext<GetEngagementManagementAcknowledgements> context, CancellationToken ct) =>
        Result<IReadOnlyList<EngagementManagementAcknowledgementView>>.Success(
            await views.ManagementAcknowledgementsAsync(context.Request.TenantId, context.Request.EngagementId, ct)
                .ConfigureAwait(false));
}
