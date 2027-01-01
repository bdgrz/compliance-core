using Cntryl.Portia;
namespace Badger.Features.Workforce.Contracts;

public interface IWorkforceRequest : IRequestBase
{
    Uuid TenantId { get; }
}
