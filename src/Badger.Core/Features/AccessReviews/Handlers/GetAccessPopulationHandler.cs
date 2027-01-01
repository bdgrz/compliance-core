using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessReviews.Models;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.Applications.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Services;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Queries;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Handlers;

/// <summary>Reads a draft from its stream, or an accepted population from its verified snapshot.</summary>
public sealed class GetAccessPopulationHandler(IAggregateReader reader, IImmutableContentStore content,
    RestrictedApplicationVisibility visibility)
    : IRequestHandler<GetAccessPopulation, AccessPopulationView>
{
    public async ValueTask<Result<AccessPopulationView>> HandleAsync(
        IRequestContext<GetAccessPopulation> context, CancellationToken ct)
    {
        var request = context.Request;
        var population = await reader.HydrateAsync(new AccessPopulation(request.TenantId,
            request.PopulationId), ct).ConfigureAwait(false);
        if (population.Opened is not { } opened)
            return AccessReviewOutcome.Failure<AccessPopulationView>(RequestErrorKind.NotFound,
                "The population was not found.");
        var userId = UserIdentityClaims.TryGetBdgrzSubject(context.Actor, out var subject)
            ? subject
            : Uuid.Empty;
        if (!await visibility.CanReadSystemInstanceAsync(request.TenantId, userId,
                opened.ApplicationId, opened.SystemInstanceId, ct).ConfigureAwait(false))
            return AccessReviewOutcome.Failure<AccessPopulationView>(RequestErrorKind.NotFound,
                "The population was not found.");
        var facts = await AccessPopulationFactsContent.ReadAsync(content, request.TenantId, population, ct)
            .ConfigureAwait(false);
        IReadOnlyList<AccessPopulationIssue> issues;
        IReadOnlyList<EffectiveAccessView> effective;
        string? attestation = null;
        if (population.IsAccepted)
        {
            var accepted = await AcceptedAccessPopulation.LoadAsync(reader, content, request.TenantId,
                request.PopulationId, ct).ConfigureAwait(false);
            if (!accepted.IsSuccess)
                return Result<AccessPopulationView>.Failure(accepted.Error);
            facts = accepted.Value.Facts;
            effective = accepted.Value.EffectiveAccess;
            attestation = accepted.Value.Header.Attestation;
            issues = [];
        }
        else
        {
            issues = AccessPopulationAnalysis.Validate(facts);
            effective = AccessPopulationAnalysis.Derive(facts);
        }
        var acceptance = population.AcceptedFact;
        return Result<AccessPopulationView>.Success(new AccessPopulationView(request.TenantId,
            population.Id, population.Revision, opened.ApplicationId, opened.SystemInstanceId,
            opened.SystemInstanceRevision, opened.ObservedAt, opened.SourceKind, opened.Source,
            population.Status, facts, issues, effective, acceptance?.CalculationId,
            acceptance?.SnapshotId, acceptance?.ContentSha256, attestation, opened.OpenedBy,
            acceptance?.AcceptedBy, acceptance?.AcceptedAt));
    }
}
