using Badger.Features.Criteria.Models;
using Badger.Features.Tenants.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Commands;

/// <summary>Cancels an exact uncommitted draft-label change.</summary>
[Discriminator("bdgrz.criteria.edition.rename.cancel", 1)]
public sealed record CancelCriteriaEditionRename(Uuid EditionId, Uuid OperationId, Uuid RenameOperationId)
    : IRequest<CriteriaOperationReceipt>, IPlatformOperatorRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => OperationId;
}
