using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.SourceFacts.Models;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessControl.Queries;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Examinations.Aggregates;
using Badger.Features.Retention.Commands;
namespace Badger.Features.AccessControl.Handlers;

/// <summary>Reads the current accepted snapshot of an engagement from its own owner.</summary>
public sealed class GetServiceEngagementAcceptanceHandler(IAggregateReader reader, IImmutableContentStore content)
    : IRequestHandler<GetServiceEngagementAcceptance, ServiceEngagementAcceptanceView>
{
    public async ValueTask<Result<ServiceEngagementAcceptanceView>> HandleAsync(
        IRequestContext<GetServiceEngagementAcceptance> context, CancellationToken ct)
    {
        var request = context.Request;
        if (request.TenantId == Uuid.Empty || request.EngagementId == Uuid.Empty)
            return NotFound();
        var owner = await reader.HydrateAsync(new ServiceEngagementIndependence(request.TenantId, request.EngagementId),
            ct).ConfigureAwait(false);
        return owner.AcceptanceResult is { } result
            ? Result<ServiceEngagementAcceptanceView>.Success(await IndependenceContent
                .ReadResultAsync<ServiceEngagementAcceptanceView>(content, IndependenceContent.Realm(request.TenantId),
                    result, ct).ConfigureAwait(false))
            : NotFound();
    }

    static Result<ServiceEngagementAcceptanceView> NotFound() => Result<ServiceEngagementAcceptanceView>.Failure(
        new RequestError(RequestErrorKind.NotFound, "The accepted engagement was not found."));
}
