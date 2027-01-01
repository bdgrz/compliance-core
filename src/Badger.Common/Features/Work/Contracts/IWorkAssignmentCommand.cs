using Cntryl.Portia;
using Badger.Features.NamedRecords.Contracts;
using Badger.Features.Operations.Contracts;
using Badger.Features.Work.Commands;
namespace Badger.Features.Work.Contracts;

/// <summary>One explicitly identified authored accountability operation on the owning per-work-item stream.</summary>
public interface IWorkAssignmentCommand : IControlOperationRequest, IIdentifiedRequest
{
    Uuid CommandId { get; }
    Uuid WorkItemId { get; }
    long ExpectedRevision { get; }
}
