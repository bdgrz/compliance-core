using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Readers;
using Badger.Features.AccessControl.Services;
using Badger.Features.AccessReviews.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditPopulations.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Boundaries.Rules;
using Badger.Features.Commitments.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Content.Services;
using Badger.Features.ControlMappings.History;
using Badger.Features.Controls.Contracts;
using Badger.Features.Controls.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.NativeOperations.History;
using Badger.Features.NativeOperations.Models;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.Readiness.Models;
using Badger.Features.Readiness.Rules;
using Badger.Features.Remediation.Processes;
using Badger.Features.Retention.Models;
using Badger.Features.Snapshots.Projections;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.SystemDescription.Projections;
using Badger.Features.Tenants.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Snapshots.Aggregates;
using Badger.Features.SystemDescription.Aggregates;
using Badger.Features.Tenants.Authorizers;
namespace Badger.Features.AccessReviews.Models;

/// <summary>
///     An accepted population read back from its immutable snapshot, with its derived effective access and the
///     current classifications of its principals. The raw snapshot never changes; classifications are read from their
///     own owners.
/// </summary>
public sealed record AcceptedAccessPopulation(AccessPopulation Population,
    PopulationSnapshot Snapshot, AccessPopulationHeader Header, AccessPopulationFacts Facts,
    IReadOnlyList<EffectiveAccessView> EffectiveAccess,
    IReadOnlyDictionary<string, IReadOnlyList<AccessPrincipalClassificationView>> Classifications)
{
    public Uuid CalculationId => Population.AcceptedFact!.CalculationId;

    /// <summary>The current explicit classification decision of a principal, or null when none was recorded.</summary>
    public AccessPrincipalClassificationView? CurrentClassification(string providerSubjectId) =>
        Classifications.TryGetValue(providerSubjectId, out var history) && history.Count > 0 ? history[^1] : null;

    /// <summary>Every classification decision of a principal in order.</summary>
    public IReadOnlyList<AccessPrincipalClassificationView> History(string providerSubjectId) =>
        Classifications.TryGetValue(providerSubjectId, out var history) ? history : [];

    /// <summary>The current explicit classification, or <c>unclassified</c> when none was recorded.</summary>
    public string ClassificationOf(string providerSubjectId) =>
        CurrentClassification(providerSubjectId)?.Classification ?? AccessReviewVocabulary.Unclassified;

    public static ValueTask<Result<AcceptedAccessPopulation>> LoadAsync(
        IAggregateReader reader, IDomainEventReader events, IImmutableContentStore content, Uuid tenantId,
        Uuid populationId, CancellationToken ct) => LoadCoreAsync(reader, events, content, tenantId, populationId, true, ct);

    public static ValueTask<Result<AcceptedAccessPopulation>> LoadAsync(
        IAggregateReader reader, IImmutableContentStore content, Uuid tenantId, Uuid populationId,
        CancellationToken ct) => LoadCoreAsync(reader, null, content, tenantId, populationId, false, ct);

    static async ValueTask<Result<AcceptedAccessPopulation>> LoadCoreAsync(
        IAggregateReader reader, IDomainEventReader? events, IImmutableContentStore content, Uuid tenantId,
        Uuid populationId, bool withClassifications, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(content);
        var population = await reader.HydrateAsync(new AccessPopulation(tenantId, populationId), ct)
            .ConfigureAwait(false);
        if (!population.IsOpened)
            return Failure(RequestErrorKind.NotFound, "The population was not found.");
        if (population.AcceptedFact is not { } accepted)
            return Failure(RequestErrorKind.Conflict, "The population has not been accepted.");
        var stored = await PopulationSnapshotContent.ReadAsync(reader, tenantId, accepted.SnapshotId,
            AccessPopulationContent.Kind, ct).ConfigureAwait(false);
        if (!stored.IsSuccess || stored.Value.Snapshot.ContentSha256 != accepted.ContentSha256)
            return Failure(RequestErrorKind.Conflict,
                "The accepted population snapshot failed integrity verification.");
        var snapshot = stored.Value.Snapshot;
        var (header, facts) = AccessPopulationContent.Read(stored.Value.Rows);
        if (header.PopulationId != populationId)
            return Failure(RequestErrorKind.Conflict,
                "The accepted population snapshot belongs to another population.");
        IReadOnlyDictionary<string, IReadOnlyList<AccessPrincipalClassificationView>> classifications;
        try
        {
            classifications = withClassifications
                ? await AccessClassifications.ReadAsync(reader, events!, content, tenantId, populationId, facts.Principals, ct)
                    .ConfigureAwait(false)
                : new Dictionary<string, IReadOnlyList<AccessPrincipalClassificationView>>();
        }
        catch (ImmutableContentIntegrityException error)
        {
            return Result<AcceptedAccessPopulation>.Failure(new RequestError(RequestErrorKind.Conflict,
                "The exact classification source cannot be verified.", error is ImmutableContentUnavailableException));
        }
        return Result<AcceptedAccessPopulation>.Success(new AcceptedAccessPopulation(population,
            snapshot, header, facts, AccessPopulationAnalysis.Derive(facts), classifications));
    }

    static Result<AcceptedAccessPopulation> Failure(RequestErrorKind kind, string message) =>
        Result<AcceptedAccessPopulation>.Failure(new RequestError(kind, message));
}
