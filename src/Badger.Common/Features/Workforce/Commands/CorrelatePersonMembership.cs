using Cntryl.Portia;
using Badger.Features.Workforce.Contracts;
using Badger.Features.AccessControl.Contracts;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Workforce.Commands;

/// <summary>
///     Correlates a roster person with the tenant platform member identified by <c>UserId</c>, or
///     clears the correlation when <c>UserId</c> is null. Correlation never grants platform access;
///     a member correlated with several people surfaces as a <c>duplicate</c> reconciliation
///     observation instead of being rejected.
/// </summary>
[Discriminator("bdgrz.workforce.person.correlate-membership", 2)]
public sealed record CorrelatePersonMembership(Uuid CommandId, Uuid TenantId, Uuid PersonId,
    long ExpectedRevision, Uuid? UserId = null) : IRequest<UnitResult>, IIdentifiedRequest, IWorkforceRequest, IClientManagementMutationRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
