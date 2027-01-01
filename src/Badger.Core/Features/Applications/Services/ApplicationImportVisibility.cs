using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.Applications.Models;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.AuditorRequests.Processes;
using Badger.Features.Evaluations.Rules;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.PolicyDistribution.Processes;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.TechnologyInventory.Models;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.UserIdentities.Processes;
using Badger.Features.AccessControl.Aggregates;
using Badger.Features.Applications.Aggregates;
using Badger.Features.Applications.Readers;
using Badger.Features.AttestRecords.Commands;
namespace Badger.Features.Applications.Services;

/// <summary>
///     Hydrates the governed application a single owner-local decision sees. A target's own stream replays only its
///     own facts: a provisional import effect never changes the published content, a publication shows when the
///     target's own settlement fact exists, and a canceled effect never advances the public revision. Responses that
///     compose several targets or can expose a batch publication that has not settled read through
///     <see cref="ApplicationPublicationReader" />, which fixes one global cut.
/// </summary>
static class ApplicationImportVisibility
{
    public static async ValueTask<DeclaredApplication> HydrateApplicationAsync(this IAggregateReader reader,
        Uuid tenantId, Uuid applicationId, CancellationToken ct = default) =>
        await reader.HydrateAsync(new DeclaredApplication(tenantId, applicationId), ct).ConfigureAwait(false);
}
