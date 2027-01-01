using Cntryl.Portia;
namespace Badger.Features.Remediation.Contracts;

public interface IWaiverManagementRequest : IRequestBase
{
    Uuid TenantId { get; }
}
