using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.AccessControl.Services;
using Badger.Features.AuditPackages.Rules;
using Badger.Features.AuditorRequests.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Incidents.Rules;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.NamedRecords.Processes;
using Badger.Features.Operations.Models;
using Badger.Features.Processes.Processes;
using Badger.Features.Programs.Readers;
using Badger.Features.Providers.History;
using Badger.Features.Providers.Rules;
using Badger.Features.SourceFacts.Models;
using Badger.Features.SourceFacts.Rules;
using Badger.Features.Tenants.Processes;
using Badger.Features.UserIdentities.Models;
using Badger.Features.Proofs.Models;
using Badger.Features.UserIdentities.Aggregates;
namespace Badger.Features.Tenants.Models;

/// <summary>
///     Only administrative display fields from the invitation stream: the latest invitation of a mailbox. The guest
///     scope stays a reference to its verified manifest and delivery state is read from the delivery process.
/// </summary>
public sealed record TenantInvitationDirectoryEntry(Uuid TenantId, Uuid InvitationId, string EmailAddress,
    string Affiliation, bool Administrator, string? BuiltInRole, DateTimeOffset ExpiresAt,
    Uuid InvitedBy, Uuid? AcceptedUserId, ImmutableContentRef? GuestProgramIdsManifest = null,
    DateOnly? GuestExpiresOn = null, bool AcceptanceRefused = false);
