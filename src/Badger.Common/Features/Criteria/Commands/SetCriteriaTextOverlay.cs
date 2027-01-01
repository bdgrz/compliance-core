using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.AttestRecords.Commands;
using Badger.Features.Criteria.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.Programs.Contracts;
namespace Badger.Features.Criteria.Commands;

/// <summary>
///     Creates or revises one tenant-supplied licensed criteria entry. <paramref name="CommandId" /> is the logical
///     operation identity, so an exact retry returns the original registration; <paramref name="ExpectedRevision" />
///     is the overlay's own revision and is 0 for the first set.
/// </summary>
[Discriminator("bdgrz.criteria.overlay.set", 2)]
public sealed record SetCriteriaTextOverlay(Uuid CommandId, Uuid TenantId, Uuid EditionId, string Identifier,
    long ExpectedRevision, CriteriaTextOverlayContent Content)
    : IRequest<CriteriaTextOverlayRegistration>, IProgramManagementRequest, IClientManagementMutationRequest,
        IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
