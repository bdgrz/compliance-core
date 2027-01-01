using Cntryl.Portia;
namespace Badger.Features.Providers.Contracts;

public interface IProviderRequest : IRequestBase
{
    Uuid TenantId { get; }
}
