using Cntryl.Portia;
using Badger.Features.AccessControl.Models;
using Badger.Features.Applications.Contracts;
using Badger.Features.NativeOperations.Models;
namespace Badger.Features.Applications.Commands;

/// <summary>
///     Seals the complete frozen plan of a batch and starts <c>ApplicationImportExecutionProcess</c>. The command
///     identity is the logical operation; an exact retry replays the original 202 acknowledgment.
/// </summary>
[Discriminator("bdgrz.application_import.accept", 2)]
public sealed record AcceptApplicationImport(Uuid CommandId, Uuid TenantId, Uuid BatchId, long ExpectedRevision)
    : IRequest<OperationAcceptedResponse>, IApplicationInventoryWriteRequest, IIdentifiedRequest, ICallable
{
    Uuid IIdentifiedRequest.RequestId => CommandId;
}
