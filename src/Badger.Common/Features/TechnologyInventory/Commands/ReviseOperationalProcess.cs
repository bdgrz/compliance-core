using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.AccessControl.Models;
using Badger.Features.Evidence.Models;
using Badger.Features.NativeOperations.Models;
using Badger.Features.TechnologyInventory.Contracts;
namespace Badger.Features.TechnologyInventory.Commands;

/// <summary>
///     Revises an operational process. <paramref name="CommandId" /> is the logical identity of the operation and
///     <paramref name="ExpectedRevision" /> the revision of the process the caller observed. The answer is the fixed
///     202 acknowledgment while the name claim and the record fact follow.
/// </summary>
[Discriminator("bdgrz.inventory.operational_process.revise", 1)]
public sealed record ReviseOperationalProcess(Uuid CommandId, Uuid TenantId, Uuid OperationalProcessId,
    long ExpectedRevision, string Name, string Purpose, Uuid OwnerPersonId, string Lifecycle,
    string? Inputs = null, string? Outputs = null)
    : IRequest<OperationAcceptedResponse>, ITechnologyInventoryWriteRequest, ICallable, IIdentifiedRequest
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
