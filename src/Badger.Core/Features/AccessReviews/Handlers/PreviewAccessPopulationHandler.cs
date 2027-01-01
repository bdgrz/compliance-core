using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Queries;
namespace Badger.Features.AccessReviews.Handlers;

public sealed class PreviewAccessPopulationHandler(IAggregateReader reader, IImmutableContentStore content,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<PreviewAccessPopulation, AccessPopulationPreview>
{
    public async ValueTask<Result<AccessPopulationPreview>> HandleAsync(
        IRequestContext<PreviewAccessPopulation> context, CancellationToken ct)
    {
        var request = context.Request;
        var population = await reader.HydrateAsync(new AccessPopulation(request.TenantId,
            request.PopulationId), ct).ConfigureAwait(false);
        if (population.Opened is not { } opened)
            return AccessReviewOutcome.Failure<AccessPopulationPreview>(RequestErrorKind.NotFound,
                "The population was not found.");
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, userId,
                opened.ApplicationId, opened.SystemInstanceId, ct)
            .ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessPopulationPreview>(RequestErrorKind.NotFound,
                "The population was not found.");
        var facts = await AccessPopulationFactsContent.ReadAsync(content, request.TenantId, population, ct)
            .ConfigureAwait(false);
        var issues = AccessPopulationAnalysis.Validate(facts);
        return Result<AccessPopulationPreview>.Success(new AccessPopulationPreview(population.Id,
            population.Revision, issues, AccessPopulationAnalysis.Derive(facts),
            issues.Count == 0 && !population.IsAccepted));
    }
}
