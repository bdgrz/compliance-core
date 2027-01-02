using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Models;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.History;
using Badger.Features.Operations.Models;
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
using Badger.Features.Tenants.Authorizers;
using Badger.Features.Work.Commands;
using Badger.Features.Workforce.Models;
namespace Badger.Features.AccessReviews.Contracts;

/// <summary>
///     The governed workforce and inventory facts access reviews correlate with. Each read fails
///     transiently rather than answering from a projection that has not reached its source.
/// </summary>
public interface IAccessReviewSources
{
    /// <summary>Lists the tenant's roster people.</summary>
    ValueTask<Result<IReadOnlyList<PersonView>>> ListPeopleAsync(Uuid tenantId,
        CancellationToken ct = default);

    /// <summary>Lists the lifecycle statuses of a person's work relationships.</summary>
    ValueTask<Result<IReadOnlyList<string>>> RelationshipStatusesAsync(Uuid tenantId,
        Uuid personId, CancellationToken ct = default);

    /// <summary>Reads a service identity with its ownership and expiry evaluated now.</summary>
    ValueTask<Result<ServiceIdentityView>> GetServiceIdentityAsync(Uuid tenantId,
        Uuid serviceIdentityId, CancellationToken ct = default);

    /// <summary>Every member linked to the application's access owner; empty without an owner or a link.</summary>
    ValueTask<Result<IReadOnlyList<Uuid>>> AccessOwnerMembersAsync(Uuid tenantId, Uuid applicationId,
        CancellationToken ct = default);
}
