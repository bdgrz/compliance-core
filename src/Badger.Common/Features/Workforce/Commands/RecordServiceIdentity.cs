using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Remediation.Models;
using Badger.Features.Workforce.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>
///     Records an active non-human identity with exactly one accountable owner (a recorded person
///     or an active team), an approved purpose, and a review date at most one year out (M0-D06).
///     An optional <c>ExpiresOn</c> must be in the future. The request ID
///     becomes the service identity ID.
/// </summary>
[Discriminator("bdgrz.workforce.service-identity.record", 1)]
public sealed record RecordServiceIdentity(Uuid TenantId, string DisplayName, string IdentityKind,
    string Purpose, string OwnerKind, Uuid OwnerId, DateOnly ReviewBy, string? Environment = null,
    DateOnly? ExpiresOn = null, string? SharedJustification = null)
    : IRequest<PortiaCreateOutcome<ServiceIdentityRegistration>>, IWorkforceRequest, IClientManagementMutationRequest, ICallable;
