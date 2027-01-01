using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.Content.Contracts;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.AccessReviews.Aggregates;
using Badger.Features.AccessReviews.Models;
using Badger.Features.Examinations.Aggregates;
namespace Badger.Features.AccessReviews.Services;

/// <summary>Reads the complete staged facts of a population from their verified immutable content.</summary>
static class AccessPopulationFactsContent
{
    static readonly AccessPopulationFacts NoFacts = new([], [], [], []);

    /// <summary>The facts currently staged on the population; an unrecorded draft has none.</summary>
    public static async Task<AccessPopulationFacts> ReadAsync(IImmutableContentStore content, Uuid tenantId,
        AccessPopulation population, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(population);
        return population.FactsContent is { } reference
            ? await AccessReviewContent.ReadAsync<AccessPopulationFacts>(content, tenantId, reference, ct)
                .ConfigureAwait(false)
            : NoFacts;
    }
}
