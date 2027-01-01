using Cntryl.Portia;
using Badger.Features.AccessControl.Contracts;
namespace Badger.Features.Evidence.Contracts;

public interface IEvidenceRedactionMutationRequest : IClientManagementMutationRequest
{
    Uuid RedactionId { get; }
}
