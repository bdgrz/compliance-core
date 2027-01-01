using Badger.Features.Criteria.Models;
using Badger.Features.Tenants.Contracts;
using Cntryl.Portia;

namespace Badger.Features.Criteria.Commands;

/// <summary>Starts publication using one exact criterion incarnation as its witness.</summary>
[Discriminator("bdgrz.criteria.edition.publication.begin", 1)]
public sealed record BeginCriteriaPublication(Uuid EditionId, Uuid AttemptId, string WitnessIdentifier,
    Uuid WitnessIncarnation)
    : IRequest<CriteriaOperationReceipt>, IPlatformOperatorRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => AttemptId;
}
