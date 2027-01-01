using Cntryl.Portia;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.Work.Models;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.AccessReviews.Readers;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>Explains an accepted population with the expectations effective when it was observed.</summary>
public sealed class GetAccessVarianceHandler(IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content,
    AccessExpectationsReader expectations, RestrictedApplicationVisibility visibility)
    : IRequestHandler<GetAccessVariance, AccessVarianceView>
{
    public async ValueTask<Result<AccessVarianceView>> HandleAsync(
        IRequestContext<GetAccessVariance> context, CancellationToken ct)
    {
        var request = context.Request;
        var population = await reader.HydrateAsync(new AccessPopulation(request.TenantId,
            request.PopulationId), ct).ConfigureAwait(false);
        if (population.Opened is not { } opened)
            return AccessReviewOutcome.Failure<AccessVarianceView>(RequestErrorKind.NotFound,
                "The population was not found.");
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, userId,
                opened.ApplicationId, opened.SystemInstanceId, ct)
            .ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessVarianceView>(RequestErrorKind.NotFound,
                "The population was not found.");
        var loaded = await AcceptedAccessPopulation.LoadAsync(reader, events, content, request.TenantId,
            request.PopulationId, ct).ConfigureAwait(false);
        if (!loaded.IsSuccess)
            return Result<AccessVarianceView>.Failure(loaded.Error);
        var accepted = loaded.Value;
        var items = await EvaluateAsync(expectations, request.TenantId, accepted, ct).ConfigureAwait(false);
        return Result<AccessVarianceView>.Success(new AccessVarianceView(request.TenantId,
            accepted.Population.Id, accepted.Snapshot.Id, accepted.CalculationId,
            accepted.Header.ObservedAt, items));
    }

    internal static async ValueTask<IReadOnlyList<AccessVarianceItemView>> EvaluateAsync(
        AccessExpectationsReader expectations, Uuid tenantId, AcceptedAccessPopulation accepted,
        CancellationToken ct)
    {
        var ledger = await expectations.ReadAsync(tenantId, accepted.Header.SystemInstanceId, ct)
            .ConfigureAwait(false);
        var observedAt = accepted.Header.ObservedAt;
        return AccessVarianceEvaluator.Evaluate(accepted.Facts, accepted.EffectiveAccess,
            accepted.ClassificationOf, ledger.EffectiveAt(observedAt), ledger.Exceptions, observedAt);
    }
}
